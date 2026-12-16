using Sbx.Application.Abstractions;
using Sbx.Application.Cash;
using Sbx.Application.Catalog;
using Sbx.Application.Clients;
using Sbx.Application.Inventory;
using Sbx.Application.Integrations;
using Sbx.Application.Sales;
using Sbx.Application.Tenancy;
using Sbx.Domain.Inventory;
using Sbx.Domain.Sales;

namespace Sbx.Application.Separados;

public sealed class SeparadoService(
    IDbSession session,
    ISeparadoRepository repository,
    IProductRepository productRepository,
    IClientRepository clientRepository,
    IStockRepository stockRepository,
    ISaleRepository saleRepository,
    ISaleStockPolicy saleStockPolicy,
    ICashRepository cashRepository,
    INumberingRepository numberingRepository,
    IClock clock,
    ICurrentUser currentUser) : ISeparadoService
{
    public async Task<SeparadoOperationResult> CreateAsync(
        SeparadoCreateRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "separados", "create");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(request.IdTienda, currentUser.IdTienda);

        if (request.IdCliente <= 0)
        {
            throw new ArgumentException("Debe seleccionar un cliente.", nameof(request));
        }

        if (request.IdVendedor <= 0)
        {
            throw new ArgumentException("Debe seleccionar un vendedor.", nameof(request));
        }

        ValidateLines(request.Lines);
        ValidatePayments(request.Payments);

        if (await clientRepository.IsDefaultClientAsync(request.IdCliente, cancellationToken))
        {
            throw new InvalidOperationException(
                "No se puede generar un separado para el cliente Consumidor final. Seleccione un cliente específico.");
        }

        var userId = GetUserId();
        var openCash = await cashRepository.GetOpenAsync(request.IdTienda, userId, cancellationToken)
            ?? throw new InvalidOperationException("No hay una caja abierta para registrar separados.");
        var now = await clock.NowAsync(cancellationToken);
        var total = decimal.Round(
            request.Lines.Sum(line => LineTotal(line)),
            2,
            MidpointRounding.AwayFromZero);
        if (total <= 0m)
        {
            throw new InvalidOperationException("El total del separado debe ser mayor que cero.");
        }

        var paid = decimal.Round(
            request.Payments.Sum(payment => payment.Amount),
            2,
            MidpointRounding.AwayFromZero);
        if (paid > total)
        {
            throw new InvalidOperationException("El abono inicial no puede superar el total del separado.");
        }

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var validateStock = await saleStockPolicy.ShouldValidateStockAsync(cancellationToken);
            var productIds = request.Lines.Select(line => line.IdProducto).Distinct().ToArray();
            var products = (await productRepository.GetByIdsAsync(productIds, cancellationToken))
                .ToDictionary(product => product.Id);
            var reservations = new List<SeparadoStockReservation>();
            var outputs = new List<(SuspendedSaleLineInput Line, IReadOnlyList<StockAllocation> Allocations)>();

            foreach (var line in request.Lines)
            {
                if (!products.TryGetValue(line.IdProducto, out var product))
                {
                    throw new InvalidOperationException($"Producto {line.IdProducto} no existe.");
                }

                if (!product.IsInventoryTracked)
                {
                    continue;
                }

                var baseQuantity = line.BaseQuantity > 0m ? line.BaseQuantity : line.Quantity;
                var lots = await stockRepository.GetLotsAsync(
                    request.IdTienda,
                    line.IdProducto,
                    cancellationToken,
                    includeNonPositive: !validateStock);
                if (!string.IsNullOrWhiteSpace(line.Lot))
                {
                    var requestedLot = line.Lot.Trim();
                    lots = lots
                        .Where(lot => string.Equals(lot.Lot, requestedLot, StringComparison.OrdinalIgnoreCase)
                                      && (line.Expiration is null || lot.Expiration == line.Expiration.Value))
                        .ToList();
                    if (lots.Count == 0)
                    {
                        throw new InvalidOperationException(
                            "El lote seleccionado no existe o no tiene stock.");
                    }
                }

                var allocations = InventoryAllocationPolicy.Allocate(
                    lots,
                    baseQuantity,
                    allowShortage: !validateStock,
                    shortageCost: product.BaseCost);
                outputs.Add((line, allocations));

                var factor = line.FactorBase > 0m ? line.FactorBase : 1m;
                var presentationName = line.UnitOfMeasure;
                foreach (var allocation in allocations)
                {
                    reservations.Add(new SeparadoStockReservation(
                        line.IdProducto,
                        allocation.Lot,
                        allocation.Expiration,
                        allocation.Quantity,
                        allocation.Cost,
                        line.IdPresentacion,
                        presentationName,
                        factor,
                        decimal.Round(allocation.Quantity / factor, 4, MidpointRounding.AwayFromZero)));
                }
            }

            var firstPayment = request.Payments[0];
            var created = await repository.CreateAsync(
                request.IdTienda,
                request.IdCliente,
                request.IdVendedor,
                firstPayment.IdMetodoPago,
                request.FechaVencimiento,
                total,
                userId,
                now,
                request.Lines,
                reservations,
                cancellationToken);

            if (outputs.Count > 0)
            {
                var exitTypeId = await stockRepository.GetExitTypeIdAsync("Separado", cancellationToken);
                foreach (var output in outputs)
                {
                    await stockRepository.CreateOutputAsync(
                        new StockOutputHeader(
                            request.IdTienda,
                            output.Line.IdProducto,
                            $"Separado {created.Numero}",
                            userId,
                            output.Allocations,
                            IdTipoSalida: exitTypeId,
                            IdPresentacion: output.Line.IdPresentacion,
                            PresentationName: output.Line.UnitOfMeasure,
                            FactorPresentacion: output.Line.FactorBase > 0m ? output.Line.FactorBase : 1m,
                            CantidadPresentacion: output.Line.Quantity,
                            NumFactura: created.Numero),
                        allowNegativeStock: !validateStock,
                        cancellationToken);
                }
            }

            var abonado = 0m;
            int? lastAbonoId = null;
            decimal? lastChange = null;
            foreach (var payment in request.Payments)
            {
                var received = payment.Received > 0m ? payment.Received : payment.Amount;
                if (received < payment.Amount)
                {
                    throw new InvalidOperationException("El valor recibido no puede ser menor que el abono.");
                }

                var change = decimal.Round(received - payment.Amount, 2, MidpointRounding.AwayFromZero);
                lastAbonoId = await repository.AddAbonoAsync(
                    request.IdTienda,
                    created.Id,
                    payment.IdMetodoPago,
                    payment.IdBanco,
                    payment.Amount,
                    received,
                    change,
                    payment.Reference,
                    openCash.Id,
                    userId,
                    now,
                    updateTotals: true,
                    cancellationToken);
                abonado += payment.Amount;
                lastChange = change;
            }

            abonado = decimal.Round(abonado, 2, MidpointRounding.AwayFromZero);
            var saldo = decimal.Round(total - abonado, 2, MidpointRounding.AwayFromZero);
            var result = new SeparadoOperationResult(
                created.Id,
                created.Numero,
                total,
                abonado,
                saldo,
                Facturado: false,
                IdAbono: lastAbonoId,
                Change: lastChange);

            if (saldo <= 0m)
            {
                result = (await ConvertToSaleAsync(
                    request.IdTienda,
                    created.Id,
                    tenantId,
                    openCash.Id,
                    userId,
                    now,
                    request.Lines,
                    reservations,
                    cancellationToken)) with
                {
                    IdAbono = lastAbonoId,
                    Change = lastChange
                };
            }

            await session.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<SeparadoOperationResult> RegisterAbonoAsync(
        SeparadoAbonoRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "separados", "update");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(request.IdTienda, currentUser.IdTienda);

        if (request.Amount <= 0m)
        {
            throw new ArgumentException("El abono debe ser mayor que cero.", nameof(request));
        }

        var userId = GetUserId();
        var openCash = await cashRepository.GetOpenAsync(request.IdTienda, userId, cancellationToken)
            ?? throw new InvalidOperationException("No hay una caja abierta para registrar abonos.");
        var now = await clock.NowAsync(cancellationToken);
        var separado = await repository.GetByIdAsync(request.IdTienda, request.IdSeparado, cancellationToken)
            ?? throw new InvalidOperationException("El separado no existe.");
        if (!string.Equals(separado.Estado, "ABIERTO", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("El separado ya no está abierto.");
        }

        if (request.Amount > separado.Saldo)
        {
            throw new InvalidOperationException("El abono no puede superar el saldo pendiente.");
        }

        var received = request.Received > 0m ? request.Received : request.Amount;
        if (received < request.Amount)
        {
            throw new InvalidOperationException("El valor recibido no puede ser menor que el abono.");
        }

        var change = decimal.Round(received - request.Amount, 2, MidpointRounding.AwayFromZero);

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var idAbono = await repository.AddAbonoAsync(
                request.IdTienda,
                request.IdSeparado,
                request.IdMetodoPago,
                request.IdBanco,
                request.Amount,
                received,
                change,
                request.Reference,
                openCash.Id,
                userId,
                now,
                updateTotals: true,
                cancellationToken);

            var updated = await repository.GetByIdAsync(request.IdTienda, request.IdSeparado, cancellationToken)
                ?? throw new InvalidOperationException("El separado no existe.");
            var result = new SeparadoOperationResult(
                updated.Id,
                updated.Numero,
                updated.Total,
                updated.Abonado,
                updated.Saldo,
                Facturado: false,
                IdAbono: idAbono,
                Change: change);

            if (updated.Saldo <= 0m)
            {
                var tenantId = TenantScope.GetTenantId(currentUser);
                result = (await ConvertToSaleAsync(
                    request.IdTienda,
                    updated.Id,
                    tenantId,
                    openCash.Id,
                    userId,
                    now,
                    updated,
                    cancellationToken)) with
                {
                    IdAbono = idAbono,
                    Change = change
                };
            }

            await session.CommitAsync(cancellationToken);
            return result;
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public async Task<SeparadoOperationResult> CancelAsync(
        SeparadoCancelRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "separados", "delete");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(request.IdTienda, currentUser.IdTienda);

        var userId = GetUserId();
        var now = await clock.NowAsync(cancellationToken);
        var separado = await repository.GetByIdAsync(request.IdTienda, request.IdSeparado, cancellationToken)
            ?? throw new InvalidOperationException("El separado no existe.");
        if (!string.Equals(separado.Estado, "ABIERTO", StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException("Solo se pueden cancelar separados abiertos.");
        }

        var openCash = await cashRepository.GetOpenAsync(request.IdTienda, userId, cancellationToken);
        if (separado.Abonado > 0m && openCash is null)
        {
            throw new InvalidOperationException(
                "Debe abrir la caja para registrar la devolución de los abonos.");
        }

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            if (separado.Abonado > 0m)
            {
                var groups = separado.Abonos
                    .Where(abono => abono.Amount > 0m)
                    .GroupBy(abono => new { abono.IdMetodoPago, abono.IdBanco });
                foreach (var group in groups)
                {
                    var amount = decimal.Round(
                        group.Sum(item => item.Amount),
                        2,
                        MidpointRounding.AwayFromZero);
                    if (amount <= 0m)
                    {
                        continue;
                    }

                    await repository.AddAbonoAsync(
                        request.IdTienda,
                        request.IdSeparado,
                        group.Key.IdMetodoPago,
                        group.Key.IdBanco,
                        -amount,
                        -amount,
                        0m,
                        $"Devolución separado {separado.Numero}",
                        openCash?.Id,
                        userId,
                        now,
                        updateTotals: false,
                        cancellationToken);
                }
            }

            var reservations = await repository.GetReservationsAsync(
                request.IdTienda,
                request.IdSeparado,
                cancellationToken);
            if (reservations.Count > 0)
            {
                var entryTypeId = await stockRepository.GetEntryTypeIdAsync(
                    "Devolución separado",
                    cancellationToken);
                var lines = reservations
                    .Select(reservation => new StockReceiptLine(
                        reservation.IdProducto,
                        reservation.CodigoLote,
                        reservation.FechaVencimiento,
                        reservation.CantidadBase,
                        reservation.CostoUnitario,
                        0m,
                        0m,
                        reservation.IdPresentacion,
                        reservation.NombrePresentacion,
                        reservation.FactorPresentacion,
                        reservation.CantidadBase,
                        reservation.CantidadPresentacion))
                    .ToList();
                await stockRepository.CreateReceiptAsync(
                    new StockReceiptHeader(
                        request.IdTienda,
                        entryTypeId,
                        null,
                        null,
                        null,
                        $"Devolución separado {separado.Numero}",
                        userId,
                        lines),
                    cancellationToken);
            }

            await repository.MarkCancelledAsync(
                request.IdTienda,
                request.IdSeparado,
                userId,
                now,
                cancellationToken);
            await session.CommitAsync(cancellationToken);

            return new SeparadoOperationResult(
                separado.Id,
                separado.Numero,
                separado.Total,
                separado.Abonado,
                0m,
                Facturado: false);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    public Task<IReadOnlyList<SeparadoListItem>> ListAsync(
        int idTienda,
        string? term,
        string? estado,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "separados", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.ListAsync(
            idTienda,
            string.IsNullOrWhiteSpace(term) ? null : term.Trim(),
            string.IsNullOrWhiteSpace(estado) ? null : estado.Trim().ToUpperInvariant(),
            from,
            to,
            Math.Clamp(take, 1, 500),
            cancellationToken);
    }

    public Task<SeparadoDto?> GetByIdAsync(
        int idTienda,
        int idSeparado,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "separados", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return repository.GetByIdAsync(idTienda, idSeparado, cancellationToken);
    }

    private async Task<SeparadoOperationResult> ConvertToSaleAsync(
        int idTienda,
        int idSeparado,
        int tenantId,
        int sessionId,
        int userId,
        DateTime now,
        IReadOnlyList<SuspendedSaleLineInput> lines,
        IReadOnlyList<SeparadoStockReservation> reservations,
        CancellationToken cancellationToken)
    {
        var separado = await repository.GetByIdAsync(idTienda, idSeparado, cancellationToken)
            ?? throw new InvalidOperationException("El separado no existe.");
        return await ConvertToSaleAsync(
            idTienda,
            idSeparado,
            tenantId,
            sessionId,
            userId,
            now,
            separado,
            cancellationToken);
    }

    private async Task<SeparadoOperationResult> ConvertToSaleAsync(
        int idTienda,
        int idSeparado,
        int tenantId,
        int sessionId,
        int userId,
        DateTime now,
        SeparadoDto separado,
        CancellationToken cancellationToken)
    {
        if (separado.IdVendedor is not int idVendedor || idVendedor <= 0)
        {
            throw new InvalidOperationException("El separado no tiene vendedor asignado.");
        }

        var number = await numberingRepository.ReserveAsync(idTienda, 21, "FV", cancellationToken);
        var saleLines = separado.Lines
            .Select(line => new SaleLine
            {
                IdProducto = line.IdProducto,
                Sku = line.Sku ?? string.Empty,
                Barcode = line.Barcode ?? string.Empty,
                ProductName = line.ProductName,
                Quantity = line.Quantity,
                BaseQuantity = line.BaseQuantity > 0m ? line.BaseQuantity : line.Quantity,
                IdPresentacion = line.IdPresentacion,
                PresentationName = string.IsNullOrWhiteSpace(line.UnitOfMeasure) ? null! : line.UnitOfMeasure,
                FactorBase = line.FactorBase > 0m ? line.FactorBase : 1m,
                UnitOfMeasure = line.UnitOfMeasure ?? string.Empty,
                UnitPrice = line.UnitPrice,
                Cost = line.Cost,
                DiscountAmount = line.DiscountAmount,
                TaxAmount = line.TaxAmount,
                TaxName = line.TaxName,
                Expiration = line.Expiration,
                Lot = string.IsNullOrWhiteSpace(line.Lot) ? "N/A" : line.Lot,
                IdPromocion = line.IdPromocion,
                NombrePromocion = line.NombrePromocion ?? string.Empty,
                TipoPromocion = line.TipoPromocion ?? string.Empty,
                ValorPromocion = line.ValorPromocion,
                FinPromocion = line.FinPromocion
            })
            .ToList();
        var payments = separado.Abonos
            .Select(abono => new SalePayment
            {
                IdMetodoPago = abono.IdMetodoPago,
                IdBanco = abono.IdBanco,
                Amount = abono.Amount,
                Received = abono.Received,
                Reference = abono.Reference,
                IdSeparadoAbono = abono.IdAbono
            })
            .ToList();
        var sale = new Sale
        {
            TenantId = tenantId,
            IdTienda = idTienda,
            IdCliente = separado.IdCliente,
            IdVendedor = idVendedor,
            IdMetodoPago = payments.LastOrDefault()?.IdMetodoPago ?? 0,
            Prefijo = number.Prefijo,
            Consecutivo = number.Consecutivo,
            Estado = "FACTURADA",
            IdAperturaCierreCaja = sessionId,
            CreationDate = now,
            Lines = saleLines,
            Payments = payments
        };
        if (sale.Paid != sale.Total)
        {
            throw new InvalidOperationException(
                $"El total abonado ({sale.Paid}) no coincide con el total del separado ({sale.Total}).");
        }

        var saleId = await saleRepository.CreateAsync(
            sale,
            [],
            userId,
            allowNegativeStock: true,
            cancellationToken);
        await repository.MarkInvoicedAsync(
            idTienda,
            idSeparado,
            saleId,
            userId,
            now,
            cancellationToken);

        return new SeparadoOperationResult(
            separado.Id,
            separado.Numero,
            separado.Total,
            separado.Abonado,
            separado.Saldo,
            Facturado: true,
            IdVenta: saleId,
            SaleNumber: number.ToString());
    }

    private static decimal LineTotal(SuspendedSaleLineInput line)
    {
        var gross = decimal.Round(line.UnitPrice * line.Quantity, 2, MidpointRounding.AwayFromZero);
        var subtotal = decimal.Round(gross - line.DiscountAmount, 2, MidpointRounding.AwayFromZero);
        return decimal.Round(subtotal + line.TaxAmount, 2, MidpointRounding.AwayFromZero);
    }

    private static void ValidateLines(IReadOnlyList<SuspendedSaleLineInput> lines)
    {
        if (lines.Count == 0)
        {
            throw new ArgumentException("El separado debe tener al menos un producto.");
        }

        if (lines.Any(line => line.Quantity <= 0m))
        {
            throw new ArgumentException("Las cantidades deben ser mayores que cero.");
        }
    }

    private static void ValidatePayments(IReadOnlyList<SeparadoPaymentInput> payments)
    {
        if (payments.Count == 0)
        {
            throw new ArgumentException("El separado debe tener al menos un abono inicial.");
        }

        if (payments.Any(payment => payment.Amount <= 0m))
        {
            throw new ArgumentException("Los abonos deben ser mayores que cero.");
        }
    }

    private int GetUserId()
        => currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");
}
