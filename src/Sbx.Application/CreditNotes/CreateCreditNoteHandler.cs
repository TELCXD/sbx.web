using Sbx.Application.Abstractions;
using Sbx.Application.Cash;
using Sbx.Application.Integrations;
using Sbx.Application.Inventory;
using Sbx.Application.Tenancy;
using Sbx.Domain.Inventory;
using Sbx.Domain.Sales;

namespace Sbx.Application.CreditNotes;

public interface ICreateCreditNoteUseCase
{
    Task<CreateCreditNoteResult> ExecuteAsync(
        CreateCreditNoteCommand command,
        CancellationToken cancellationToken);
}

public sealed class CreateCreditNoteHandler(
    IDbSession session,
    IClock clock,
    ICurrentUser currentUser,
    ICreditNoteRepository repository,
    INumberingRepository numberingRepository,
    IStockRepository stockRepository,
    IPackageAssemblyRepository? packageAssemblyRepository = null,
    ICashRepository? cashRepository = null) : ICreateCreditNoteUseCase
{
    public const int CreditNoteDocumentType = 22;
    public const string InventoryEntryType = "Nota crédito";
    public const string ReturnLot = "DEVOLUCION";

    private const decimal QuantityTolerance = 0.00005m;

    public async Task<CreateCreditNoteResult> ExecuteAsync(
        CreateCreditNoteCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        PermissionGuard.Ensure(currentUser, "notacredito", "create");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(command.IdTienda, currentUser.IdTienda);
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var motivo = command.Motivo?.Trim();
        if (string.IsNullOrWhiteSpace(motivo))
        {
            throw new ArgumentException("El motivo de la nota crédito es obligatorio.", nameof(command));
        }

        if (motivo.Length > 255)
        {
            throw new ArgumentException("El motivo no puede superar 255 caracteres.", nameof(command));
        }

        if (command.Lines is null || command.Lines.Count == 0)
        {
            throw new ArgumentException(
                "Debe seleccionar al menos un producto o cantidad a acreditar.",
                nameof(command));
        }

        var requestedLines = new Dictionary<int, decimal>();
        foreach (var line in command.Lines)
        {
            if (line.IdDetalleVenta <= 0)
            {
                throw new ArgumentException(
                    "La línea de venta a acreditar no es válida.",
                    nameof(command));
            }

            var quantity = decimal.Round(line.Quantity, 4, MidpointRounding.AwayFromZero);
            if (quantity <= 0m)
            {
                throw new ArgumentException(
                    "La cantidad a acreditar debe ser mayor que cero.",
                    nameof(command));
            }

            if (!requestedLines.TryAdd(line.IdDetalleVenta, quantity))
            {
                throw new ArgumentException(
                    "No se puede seleccionar dos veces la misma línea de venta.",
                    nameof(command));
            }
        }

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        var openCashSession = cashRepository is null
            ? null
            : await cashRepository.GetOpenAsync(command.IdTienda, userId, cancellationToken);

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var sale = await repository.GetSaleAsync(
                tenantId,
                command.IdTienda,
                command.IdVenta,
                UserFilter,
                forUpdate: true,
                cancellationToken)
                ?? throw new InvalidOperationException("La venta no existe o no está disponible.");

            if (!string.Equals(sale.Estado, "FACTURADA", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("Solo se pueden anular ventas en estado FACTURADA.");
            }

            if (sale.Lines.Count == 0)
            {
                throw new InvalidOperationException("La venta no tiene líneas para anular.");
            }

            var saleLinesById = sale.Lines.ToDictionary(line => line.IdDetalleVenta);
            var selections = new List<(CreditNoteSaleLineDto SaleLine, CreditNoteLine NoteLine)>();
            var selectedQuantities = new Dictionary<int, decimal>();

            foreach (var (idDetalleVenta, requestedQuantity) in requestedLines)
            {
                if (!saleLinesById.TryGetValue(idDetalleVenta, out var saleLine))
                {
                    throw new InvalidOperationException(
                        "La línea seleccionada no pertenece a la venta.");
                }

                var remaining = CreditNoteCalculator.GetRemainingQuantity(saleLine);
                if (remaining <= 0m)
                {
                    throw new InvalidOperationException(
                        $"El producto {saleLine.ProductName} ya fue acreditado en su totalidad.");
                }

                if (requestedQuantity > remaining + QuantityTolerance)
                {
                    throw new InvalidOperationException(
                        $"La cantidad a acreditar de {saleLine.ProductName} supera la cantidad disponible ({remaining:0.####}).");
                }

                var quantity = requestedQuantity > remaining ? remaining : requestedQuantity;
                var amounts = CreditNoteCalculator.Calculate(saleLine, quantity);

                selections.Add((saleLine, new CreditNoteLine
                {
                    IdDetalleVenta = saleLine.IdDetalleVenta,
                    IdProducto = saleLine.IdProducto,
                    Sku = saleLine.Sku,
                    Barcode = saleLine.Barcode,
                    ProductName = saleLine.ProductName,
                    Quantity = amounts.Quantity,
                    BaseQuantity = amounts.BaseQuantity,
                    IdPresentacion = saleLine.IdPresentacion,
                    PresentationName = saleLine.PresentationName,
                    FactorBase = saleLine.FactorBase,
                    UnitOfMeasure = saleLine.UnitOfMeasure,
                    UnitPrice = saleLine.UnitPrice,
                    DiscountAmount = amounts.DiscountAmount,
                    TaxName = saleLine.TaxName,
                    TaxAmount = amounts.TaxAmount,
                    Expiration = saleLine.Expiration,
                    Cost = saleLine.Cost,
                    IdPromocion = saleLine.IdPromocion,
                    NombrePromocion = saleLine.NombrePromocion,
                    TipoPromocion = saleLine.TipoPromocion,
                    ValorPromocion = saleLine.ValorPromocion,
                    FinPromocion = saleLine.FinPromocion
                }));
                selectedQuantities[idDetalleVenta] = amounts.Quantity;
            }

            var saleFullyCredited = sale.Lines.All(line =>
            {
                var selected = selectedQuantities.TryGetValue(line.IdDetalleVenta, out var quantity)
                    ? quantity
                    : 0m;
                return line.CreditedQuantity + selected >= line.Quantity - QuantityTolerance;
            });

            var paymentMethodId = command.IdMetodoPago ?? sale.PaymentMethodId;
            if (paymentMethodId is <= 0)
            {
                paymentMethodId = null;
            }

            var noteLines = selections
                .Select(selection => selection.NoteLine)
                .ToList();
            var noteTotal = decimal.Round(
                noteLines.Sum(line => line.Total),
                2,
                MidpointRounding.AwayFromZero);

            var isCashRefund = paymentMethodId is int refundMethodId
                && await repository.IsCashPaymentMethodAsync(refundMethodId, cancellationToken);
            if (isCashRefund)
            {
                if (cashRepository is null || openCashSession is null)
                {
                    throw new InvalidOperationException(
                        "No hay una caja abierta para registrar un reembolso en efectivo.");
                }

                var totals = await cashRepository.GetTotalsAsync(
                    command.IdTienda,
                    openCashSession.Id,
                    cancellationToken);
                var availableCash = decimal.Round(
                    openCashSession.DeclaredOpeningAmount + totals.Cash - totals.CashOut,
                    2,
                    MidpointRounding.AwayFromZero);
                if (noteTotal > availableCash)
                {
                    throw new InvalidOperationException(
                        $"No hay suficiente efectivo en caja para el reembolso. Disponible: {availableCash:N2}. Reembolso solicitado: {noteTotal:N2}. Seleccione otro método de reembolso o revise la caja.");
                }
            }

            var number = await numberingRepository.ReserveAsync(
                command.IdTienda,
                CreditNoteDocumentType,
                cancellationToken);
            var now = await clock.NowAsync(cancellationToken);

            var creditNote = new CreditNote
            {
                TenantId = tenantId,
                IdTienda = command.IdTienda,
                IdVenta = command.IdVenta,
                Prefijo = number.Prefijo,
                Consecutivo = number.Consecutivo,
                Motivo = motivo,
                Estado = "REGISTRADA",
                EstadoDIAN = "PENDIENTE EMITIR",
                CreationDate = now,
                IdUserAction = userId,
                IdAperturaCierreCaja = openCashSession?.Id,
                IdMetodoPago = paymentMethodId,
                Lines = noteLines
            };

            var idNotaCredito = await repository.CreateAsync(creditNote, cancellationToken);
            await RegisterInventoryEntryAsync(
                tenantId,
                command.IdTienda,
                sale,
                selections,
                number,
                motivo,
                userId,
                cancellationToken);
            if (saleFullyCredited)
            {
                await repository.MarkSaleAnnuledAsync(
                    tenantId,
                    command.IdTienda,
                    command.IdVenta,
                    userId,
                    now,
                    cancellationToken);
            }

            await session.CommitAsync(cancellationToken);

            return new CreateCreditNoteResult(
                idNotaCredito,
                number.ToString(),
                creditNote.Total,
                saleFullyCredited);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task RegisterInventoryEntryAsync(
        int tenantId,
        int idTienda,
        CreditNoteSaleDto sale,
        IReadOnlyList<(CreditNoteSaleLineDto SaleLine, CreditNoteLine NoteLine)> lines,
        DocumentNumber number,
        string motivo,
        int userId,
        CancellationToken cancellationToken)
    {
        var receiptLines = new List<StockReceiptLine>();

        foreach (var (saleLine, noteLine) in lines)
        {
            if (!saleLine.IsInventoryTracked)
            {
                continue;
            }

            if (string.Equals(saleLine.TipoProducto, "Paquete", StringComparison.OrdinalIgnoreCase)
                && !string.IsNullOrWhiteSpace(saleLine.Lot)
                && packageAssemblyRepository is not null)
            {
                var assembly = await packageAssemblyRepository.GetByLotAsync(
                    tenantId,
                    idTienda,
                    saleLine.IdProducto,
                    saleLine.Lot,
                    cancellationToken);
                if (assembly is not null
                    && string.Equals(assembly.Estado, "REGISTRADO", StringComparison.OrdinalIgnoreCase))
                {
                    AddPackageComponentReturns(
                        assembly,
                        noteLine.Quantity,
                        receiptLines);
                    continue;
                }
            }

            var quantity = noteLine.BaseQuantity > 0m
                ? noteLine.BaseQuantity
                : noteLine.Quantity;
            receiptLines.Add(new StockReceiptLine(
                noteLine.IdProducto,
                GetReturnLot(saleLine.Lot),
                saleLine.Expiration ?? InventoryDates.NoExpiration,
                quantity,
                saleLine.Cost,
                0m,
                0m,
                noteLine.IdPresentacion,
                string.IsNullOrWhiteSpace(noteLine.PresentationName)
                    ? null
                    : noteLine.PresentationName,
                noteLine.FactorBase > 0m ? noteLine.FactorBase : 1m,
                quantity,
                noteLine.Quantity));
        }

        if (receiptLines.Count == 0)
        {
            return;
        }

        var idTipoEntrada = await stockRepository.GetEntryTypeIdAsync(
            InventoryEntryType,
            cancellationToken);
        var receipt = new StockReceiptHeader(
            idTienda,
            idTipoEntrada,
            null,
            null,
            number.ToString(),
            $"Nota crédito {number} - venta {sale.Number} - {motivo}",
            userId,
            receiptLines);

        await stockRepository.CreateReceiptAsync(receipt, cancellationToken);
    }

    private static void AddPackageComponentReturns(
        PackageAssemblyDto assembly,
        decimal returnedPackages,
        ICollection<StockReceiptLine> receiptLines)
    {
        var remaining = assembly.Components
            .GroupBy(component => (component.IdProducto, component.IdPresentacion))
            .ToDictionary(
                group => group.Key,
                group => group.First().CantidadPorPaquete * returnedPackages);

        foreach (var component in assembly.Components)
        {
            var key = (component.IdProducto, component.IdPresentacion);
            if (!remaining.TryGetValue(key, out var needed) || needed <= 0m)
            {
                continue;
            }

            var take = Math.Min(component.CantidadBase, needed);
            if (take <= 0m)
            {
                continue;
            }

            var factor = component.FactorPresentacion > 0m
                ? component.FactorPresentacion
                : 1m;
            receiptLines.Add(new StockReceiptLine(
                component.IdProducto,
                string.IsNullOrWhiteSpace(component.Lot) ? ReturnLot : component.Lot.Trim(),
                component.Expiration,
                take,
                component.CostoUnitario,
                0m,
                0m,
                component.IdPresentacion,
                string.IsNullOrWhiteSpace(component.PresentationName)
                    ? null
                    : component.PresentationName,
                factor,
                take,
                decimal.Round(take / factor, 4, MidpointRounding.AwayFromZero)));
            remaining[key] = needed - take;
        }

        if (remaining.Values.Any(value => value > 0.0001m))
        {
            throw new InvalidOperationException(
                "El armado del paquete no tiene detalle suficiente para restaurar los componentes.");
        }
    }

    private static string GetReturnLot(string? lot)
        => string.IsNullOrWhiteSpace(lot)
           || string.Equals(lot, "N/A", StringComparison.OrdinalIgnoreCase)
            ? ReturnLot
            : lot.Trim();

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}
