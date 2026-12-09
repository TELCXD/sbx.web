using System.Text.Json;
using Sbx.Application.Abstractions;
using Sbx.Application.Cash;
using Sbx.Application.Catalog;
using Sbx.Application.Integrations;
using Sbx.Application.Inventory;
using Sbx.Application.Promotions;
using Sbx.Application.Quotations;
using Sbx.Application.Receipts;
using Sbx.Application.Tenancy;
using Sbx.Domain.Catalog;
using Sbx.Domain.Inventory;
using Sbx.Domain.Pricing;
using Sbx.Domain.Sales;

namespace Sbx.Application.Sales;

public interface ICreateSaleUseCase
{
    Task<CreateSaleResult> ExecuteAsync(CreateSaleCommand command, CancellationToken cancellationToken);
}

public sealed class CreateSaleHandler(
    IDbSession session,
    IClock clock,
    ICurrentUser currentUser,
    IProductRepository productRepository,
    IProductPresentationRepository presentationRepository,
    IStockRepository stockRepository,
    ISaleStockPolicy saleStockPolicy,
    INumberingRepository numberingRepository,
    ISaleRepository saleRepository,
    ISuspendedSaleRepository suspendedSaleRepository,
    IInvoiceOutboxRepository outboxRepository,
    ICashRepository cashRepository,
    IPosReceiptService receiptService,
    IQuotationRepository quotationRepository,
    IPromotionPricingService promotionPricingService) : ICreateSaleUseCase
{
    public async Task<CreateSaleResult> ExecuteAsync(
        CreateSaleCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        Validate(command);
        PermissionGuard.Ensure(currentUser, "ventas", "create");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(command.IdTienda, currentUser.IdTienda);
        var userId = currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");
        var openCashSession = await cashRepository.GetOpenAsync(command.IdTienda, userId, cancellationToken)
            ?? throw new InvalidOperationException("No hay una caja abierta para el usuario.");
        var validateStock = await saleStockPolicy.ShouldValidateStockAsync(cancellationToken);
        var now = await clock.NowAsync(cancellationToken);
        var today = DateOnly.FromDateTime(now);

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            if (command.IdCotizacion is int idCotizacion)
            {
                PermissionGuard.Ensure(currentUser, "cotizacion", "update");
                var quotation = await quotationRepository.GetByIdAsync(
                    tenantId,
                    command.IdTienda,
                    idCotizacion,
                    currentUser.IsAdmin ? null : currentUser.UserId,
                    forUpdate: true,
                    cancellationToken)
                    ?? throw new InvalidOperationException("La cotización no existe o no está disponible.");

                if (!string.Equals(quotation.Estado, "PENDIENTE", StringComparison.OrdinalIgnoreCase)
                    || quotation.IdVenta is not null)
                {
                    throw new InvalidOperationException("La cotización ya fue facturada o anulada.");
                }

                if (quotation.FechaVencimiento is { } expiration
                    && DateOnly.FromDateTime(expiration) < today)
                {
                    throw new InvalidOperationException("La cotización está vencida.");
                }
            }

            var ids = command.Items.Select(item => item.IdProducto).Distinct().ToArray();
            var products = (await productRepository.GetByIdsAsync(ids, cancellationToken))
                .ToDictionary(product => product.Id);

            var lines = new List<SaleLine>();
            var decrements = new List<(int IdProducto, StockAllocation Allocation)>();
            var saleOutputLines = new List<SaleOutputLine>();

            foreach (var item in command.Items)
            {
                if (!products.TryGetValue(item.IdProducto, out var product))
                {
                    throw new InvalidOperationException($"Producto {item.IdProducto} no existe.");
                }

                var pricing = await productRepository.GetPricingDataAsync(
                    product.Id, command.IdCliente, cancellationToken);

                ProductPresentationDto? presentation = null;
                if (item.IdPresentacion is int idPresentacion)
                {
                    presentation = await presentationRepository.GetByIdAsync(
                        tenantId,
                        idPresentacion,
                        cancellationToken);

                    if (presentation is null
                        || presentation.IdProducto != product.Id
                        || !presentation.Activo)
                    {
                        throw new InvalidOperationException(
                            $"La presentación del producto {product.Name} no está disponible.");
                    }

                    if (!presentation.PermiteCantidadDecimal
                        && !string.Equals(product.SaleType, "PESO", StringComparison.OrdinalIgnoreCase)
                        && item.Quantity != decimal.Truncate(item.Quantity))
                    {
                        throw new ArgumentException(
                            $"La presentación {presentation.Nombre} no permite cantidades decimales.");
                    }
                }

                var factorBase = presentation?.FactorBase ?? 1m;
                if (factorBase <= 0)
                {
                    throw new InvalidOperationException(
                        $"El factor de la presentación del producto {product.Name} es inválido.");
                }

                var baseQuantity = decimal.Round(
                    item.Quantity * factorBase,
                    4,
                    MidpointRounding.AwayFromZero);

                var fallbackPrice = presentation?.ResolverPrecio(today)
                    ?? PricingPolicy.Resolve(
                        new PricingContext(
                            product.BasePrice,
                            pricing.CustomerPrice,
                            pricing.ListPrice,
                            pricing.ListStartDate,
                            pricing.ListEndDate,
                            pricing.PromotionPercent,
                            pricing.PromotionEndDate),
                        today).UnitPrice;

                var promotion = item.ApplyPromotion
                    ? await promotionPricingService.ResolveAsync(
                        product.Id,
                        presentation?.Id,
                        presentation?.PrecioVenta ?? product.BasePrice,
                        cancellationToken)
                    : null;

                var unitPrice = promotion is { HasPromotion: true }
                    ? promotion.FinalPrice
                    : item.UnitPrice ?? fallbackPrice;
                var linePromotionId = promotion is { HasPromotion: true }
                    ? promotion.IdPromocion
                    : item.IdPromocion;
                var linePromotionName = promotion is { HasPromotion: true }
                    ? promotion.NombrePromocion ?? string.Empty
                    : item.PromotionName ?? string.Empty;
                var linePromotionType = promotion is { HasPromotion: true }
                    ? promotion.Tipo ?? string.Empty
                    : item.PromotionType ?? string.Empty;
                var linePromotionValue = promotion is { HasPromotion: true }
                    ? promotion.Porcentaje ?? promotion.Valor
                    : item.PromotionValue;
                var linePromotionEnd = promotion is { HasPromotion: true }
                    ? promotion.FechaFin
                    : item.PromotionEndDate;

                var gross = decimal.Round(unitPrice * item.Quantity, 2, MidpointRounding.AwayFromZero);
                var lineDiscountAmount = item.DiscountAmount is decimal fixedDiscount
                    ? decimal.Clamp(
                        decimal.Round(fixedDiscount, 2, MidpointRounding.AwayFromZero),
                        0m,
                        gross)
                    : decimal.Round(
                        gross * decimal.Clamp(item.DiscountPercent, 0m, 100m) / 100m,
                        2,
                        MidpointRounding.AwayFromZero);
                var allocations = await GetAllocationsAsync(
                    product,
                    command.IdTienda,
                    baseQuantity,
                    validateStock,
                    item.Lot,
                    item.Expiration,
                    cancellationToken);
                var allocatedDiscount = 0m;

                for (var index = 0; index < allocations.Count; index++)
                {
                    var allocation = allocations[index];
                    var allocationPresentationQuantity = decimal.Round(
                        allocation.Quantity / factorBase,
                        4,
                        MidpointRounding.AwayFromZero);
                    var allocationGross = decimal.Round(
                        unitPrice * allocationPresentationQuantity,
                        2,
                        MidpointRounding.AwayFromZero);
                    var allocationDiscount = index == allocations.Count - 1
                        ? decimal.Round(lineDiscountAmount - allocatedDiscount, 2, MidpointRounding.AwayFromZero)
                        : decimal.Round(
                            lineDiscountAmount * allocationPresentationQuantity / item.Quantity,
                            2,
                            MidpointRounding.AwayFromZero);
                    allocationDiscount = decimal.Clamp(allocationDiscount, 0m, allocationGross);
                    allocatedDiscount += allocationDiscount;

                    var taxable = decimal.Round(allocationGross - allocationDiscount, 2, MidpointRounding.AwayFromZero);
                    var taxAmount = decimal.Round(taxable * product.TaxRate / 100m, 2, MidpointRounding.AwayFromZero);

                    lines.Add(new SaleLine
                    {
                        IdProducto = product.Id,
                        Sku = product.Sku ?? string.Empty,
                        Barcode = string.IsNullOrWhiteSpace(item.Barcode)
                            ? product.Barcode ?? string.Empty
                            : item.Barcode.Trim(),
                        ProductName = product.Name,
                        Quantity = allocationPresentationQuantity,
                        BaseQuantity = allocation.Quantity,
                        IdPresentacion = presentation?.Id,
                        PresentationName = presentation?.Nombre ?? string.Empty,
                        FactorBase = factorBase,
                        UnitPrice = unitPrice,
                        Cost = allocation.Cost,
                        DiscountAmount = allocationDiscount,
                        TaxAmount = taxAmount,
                        TaxName = product.TaxRate > 0 ? "IVA" : "No aplica",
                        Expiration = allocation.Expiration == DateOnly.MaxValue ? null : allocation.Expiration,
                        Lot = allocation.Lot,
                        IdPromocion = linePromotionId,
                        NombrePromocion = linePromotionName,
                        TipoPromocion = linePromotionType,
                        ValorPromocion = linePromotionValue,
                        FinPromocion = linePromotionEnd
                    });

                    if (product.IsInventoryTracked)
                    {
                        decrements.Add((product.Id, allocation));
                        saleOutputLines.Add(new SaleOutputLine(
                            product.Id,
                            allocation,
                            presentation?.Id,
                            presentation?.Nombre,
                            factorBase,
                            allocationPresentationQuantity));
                    }
                }
            }

            var payments = command.Payments.Select(payment => new SalePayment
            {
                IdMetodoPago = payment.IdMetodoPago,
                IdBanco = payment.IdBanco,
                Amount = payment.Amount,
                Received = payment.Received,
                Reference = payment.Reference
            }).ToList();

            var number = await numberingRepository.ReserveAsync(command.IdTienda, 21, "FV", cancellationToken);

            var sale = new Sale
            {
                TenantId = currentUser.TenantId!.Value,
                IdTienda = command.IdTienda,
                IdCliente = command.IdCliente,
                IdVendedor = command.IdVendedor,
                IdMetodoPago = command.IdMetodoPago,
                Prefijo = number.Prefijo,
                Consecutivo = number.Consecutivo,
                Estado = "FACTURADA",
                IdAperturaCierreCaja = openCashSession.Id,
                CreationDate = now,
                Lines = lines,
                Payments = payments
            };

            if (sale.Paid != sale.Total)
            {
                throw new InvalidOperationException(
                    $"El total pagado ({sale.Paid}) no coincide con el total de la venta ({sale.Total}).");
            }

            var saleId = await saleRepository.CreateAsync(
                sale,
                decrements,
                userId,
                allowNegativeStock: !validateStock,
                cancellationToken);

            if (decrements.Count > 0)
            {
                await stockRepository.CreateSaleOutputAsync(
                    new SaleOutputHeader(
                        command.IdTienda,
                        number.ToString(),
                        userId,
                        sale.CreationDate,
                        saleOutputLines),
                    cancellationToken);
            }

            var payload = JsonSerializer.Serialize(new
            {
                sale.IdTienda,
                IdVenta = saleId,
                Number = number.ToString(),
                sale.Total,
                Lines = sale.Lines.Select(line => new
                {
                    line.IdProducto,
                    line.Sku,
                    line.Quantity,
                    line.UnitPrice,
                    line.TaxAmount,
                    line.Total
                })
            });

            await outboxRepository.EnqueueAsync(
                new InvoiceOutboxMessage(
                    sale.IdTienda,
                    "FV",
                    saleId,
                    Guid.NewGuid(),
                    payload,
                    now),
                cancellationToken);

            if (command.IdCotizacion is int convertedId)
            {
                var converted = await quotationRepository.MarkConvertedAsync(
                    tenantId,
                    command.IdTienda,
                    convertedId,
                    saleId,
                    currentUser.IsAdmin ? null : currentUser.UserId,
                    now,
                    cancellationToken);
                if (!converted)
                {
                    throw new InvalidOperationException(
                        "No se pudo marcar la cotización como facturada.");
                }
            }

            if (command.IdVentaSuspendida is int suspendedId)
            {
                var marked = await suspendedSaleRepository.MarkInvoicedAsync(
                    command.IdTienda,
                    suspendedId,
                    saleId,
                    currentUser.IsAdmin ? null : currentUser.UserId,
                    userId,
                    now,
                    cancellationToken);

                if (!marked)
                {
                    throw new InvalidOperationException(
                        "La venta suspendida ya no está disponible o fue facturada.");
                }
            }

            await session.CommitAsync(cancellationToken);

            PosReceiptResult? receipt = null;
            try
            {
                receipt = await receiptService.GenerateAndPrintAsync(
                    saleId,
                    command.TerminalCode,
                    cancellationToken);
            }
            catch (Exception exception)
            {
                receipt = new PosReceiptResult(
                    false,
                    null,
                    exception.Message,
                    false,
                    exception.Message,
                    null);
            }

            return new CreateSaleResult(saleId, number.ToString(), sale.Total, sale.Paid, receipt);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private async Task<IReadOnlyList<StockAllocation>> GetAllocationsAsync(
        Product product,
        int idTienda,
        decimal baseQuantity,
        bool validateStock,
        string? lot,
        DateOnly? expiration,
        CancellationToken cancellationToken)
    {
        if (!product.IsInventoryTracked)
        {
            return [new StockAllocation("N/A", DateOnly.MaxValue, baseQuantity, product.BaseCost)];
        }

        var lots = await stockRepository.GetLotsAsync(
            idTienda,
            product.Id,
            cancellationToken,
            includeNonPositive: !validateStock);

        if (!string.IsNullOrWhiteSpace(lot))
        {
            var requestedLot = lot.Trim();
            lots = lots
                .Where(item => string.Equals(
                        item.Lot,
                        requestedLot,
                        StringComparison.OrdinalIgnoreCase)
                    && (expiration is null || item.Expiration == expiration.Value))
                .ToList();

            if (lots.Count == 0)
            {
                throw new InvalidOperationException(
                    "El lote seleccionado no existe o no tiene stock.");
            }
        }

        return InventoryAllocationPolicy.Allocate(
            lots,
            baseQuantity,
            allowShortage: !validateStock,
            shortageCost: product.BaseCost);
    }

    private static void Validate(CreateSaleCommand command)
    {
        if (command.Items.Count == 0)
        {
            throw new ArgumentException("La venta debe tener al menos un item.", nameof(command));
        }

        if (command.Items.Any(item => item.Quantity <= 0))
        {
            throw new ArgumentException("Las cantidades deben ser mayores que cero.", nameof(command));
        }

        if (command.Items.Any(item => item.DiscountPercent < 0 || item.DiscountPercent > 100))
        {
            throw new ArgumentException("El descuento debe estar entre 0 y 100 por ciento.", nameof(command));
        }

        if (command.Payments.Count == 0)
        {
            throw new ArgumentException("La venta debe tener al menos un pago.", nameof(command));
        }

        if (command.Payments.Any(payment => payment.Amount <= 0))
        {
            throw new ArgumentException("Los montos de pago deben ser mayores que cero.", nameof(command));
        }
    }
}
