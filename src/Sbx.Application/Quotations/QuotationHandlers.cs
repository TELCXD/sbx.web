using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Integrations;
using Sbx.Application.Promotions;
using Sbx.Application.Tenancy;
using Sbx.Domain.Sales;

namespace Sbx.Application.Quotations;

public interface ICreateQuotationUseCase
{
    Task<QuotationResult> ExecuteAsync(
        CreateQuotationCommand command,
        CancellationToken cancellationToken);
}

public interface IUpdateQuotationUseCase
{
    Task<QuotationResult> ExecuteAsync(
        UpdateQuotationCommand command,
        CancellationToken cancellationToken);
}

public interface ICancelQuotationUseCase
{
    Task ExecuteAsync(
        int idTienda,
        int idCotizacion,
        CancellationToken cancellationToken);
}

public sealed class CreateQuotationHandler(
    IDbSession session,
    IClock clock,
    ICurrentUser currentUser,
    IQuotationRepository repository,
    IProductRepository productRepository,
    IProductPresentationRepository presentationRepository,
    INumberingRepository numberingRepository,
    IPromotionPricingService promotionPricingService) : ICreateQuotationUseCase
{
    public const int QuotationDocumentType = 20;

    public async Task<QuotationResult> ExecuteAsync(
        CreateQuotationCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        PermissionGuard.Ensure(currentUser, "cotizacion", "create");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(command.IdTienda, currentUser.IdTienda);
        var userId = currentUser.UserId
            ?? throw new InvalidOperationException("No hay usuario autenticado.");
        ValidateDays(command.DiasVencimiento);
        var lines = await QuotationLineBuilder.BuildAsync(
            command.Lines,
            productRepository,
            presentationRepository,
            promotionPricingService,
            tenantId,
            cancellationToken);

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var number = await numberingRepository.ReserveAsync(
                command.IdTienda,
                QuotationDocumentType,
                cancellationToken);
            var now = await clock.NowAsync(cancellationToken);
            var quotation = new Quotation
            {
                TenantId = tenantId,
                IdTienda = command.IdTienda,
                IdCliente = command.IdCliente,
                IdVendedor = command.IdVendedor,
                Prefijo = number.Prefijo,
                Consecutivo = number.Consecutivo,
                Estado = "PENDIENTE",
                DiasVencimiento = command.DiasVencimiento,
                CreationDate = now,
                FechaVencimiento = now.AddDays(command.DiasVencimiento),
                IdUserAction = userId,
                Lines = lines
            };

            var id = await repository.CreateAsync(quotation, cancellationToken);
            await session.CommitAsync(cancellationToken);
            return new QuotationResult(id, number.ToString());
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private static void ValidateDays(int days)
    {
        if (days is < 1 or > 365)
        {
            throw new ArgumentException("Los días de validez deben estar entre 1 y 365.", nameof(days));
        }
    }

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}

public sealed class UpdateQuotationHandler(
    IDbSession session,
    IClock clock,
    ICurrentUser currentUser,
    IQuotationRepository repository,
    IProductRepository productRepository,
    IProductPresentationRepository presentationRepository,
    IPromotionPricingService promotionPricingService) : IUpdateQuotationUseCase
{
    public async Task<QuotationResult> ExecuteAsync(
        UpdateQuotationCommand command,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(command);
        PermissionGuard.Ensure(currentUser, "cotizacion", "update");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(command.IdTienda, currentUser.IdTienda);
        if (command.DiasVencimiento is < 1 or > 365)
        {
            throw new ArgumentException("Los días de validez deben estar entre 1 y 365.", nameof(command));
        }

        var lines = await QuotationLineBuilder.BuildAsync(
            command.Lines,
            productRepository,
            presentationRepository,
            promotionPricingService,
            tenantId,
            cancellationToken);

        if (session.HasActiveTransaction)
        {
            throw new InvalidOperationException("Ya existe una transacción activa en la sesión.");
        }

        await session.BeginTransactionAsync(cancellationToken);
        try
        {
            var existing = await repository.GetByIdAsync(
                tenantId,
                command.IdTienda,
                command.IdCotizacion,
                UserFilter,
                forUpdate: true,
                cancellationToken)
                ?? throw new InvalidOperationException("La cotización no existe o no está disponible.");

            if (!string.Equals(existing.Estado, "PENDIENTE", StringComparison.OrdinalIgnoreCase)
                || existing.IdVenta is not null)
            {
                throw new InvalidOperationException("Solo se pueden editar cotizaciones pendientes.");
            }

            var now = await clock.NowAsync(cancellationToken);
            var quotation = new Quotation
            {
                Id = existing.Id,
                TenantId = existing.TenantId,
                IdTienda = existing.IdTienda,
                IdCliente = command.IdCliente,
                IdVendedor = command.IdVendedor,
                Prefijo = existing.Prefijo,
                Consecutivo = existing.Consecutivo,
                Estado = existing.Estado,
                IdVenta = existing.IdVenta,
                DiasVencimiento = command.DiasVencimiento,
                CreationDate = existing.CreationDate,
                FechaVencimiento = now.AddDays(command.DiasVencimiento),
                UpdateDate = now,
                IdUserAction = existing.IdUserAction,
                Lines = lines
            };

            var updated = await repository.UpdateAsync(quotation, cancellationToken);
            if (!updated)
            {
                throw new InvalidOperationException("La cotización no existe, ya fue facturada o anulada.");
            }

            await session.CommitAsync(cancellationToken);
            return new QuotationResult(quotation.Id, quotation.Number);
        }
        catch
        {
            await session.RollbackAsync(cancellationToken);
            throw;
        }
    }

    private int? UserFilter => currentUser.IsAdmin ? null : currentUser.UserId;
}

public sealed class CancelQuotationHandler(
    IClock clock,
    ICurrentUser currentUser,
    IQuotationRepository repository) : ICancelQuotationUseCase
{
    public async Task ExecuteAsync(
        int idTienda,
        int idCotizacion,
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "cotizacion", "delete");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        var now = await clock.NowAsync(cancellationToken);
        var cancelled = await repository.CancelAsync(
            tenantId,
            idTienda,
            idCotizacion,
            currentUser.IsAdmin ? null : currentUser.UserId,
            now,
            cancellationToken);
        if (!cancelled)
        {
            throw new InvalidOperationException(
                "La cotización no existe, ya fue facturada o anulada.");
        }
    }
}

internal static class QuotationLineBuilder
{
    public static async Task<IReadOnlyList<QuotationLine>> BuildAsync(
        IReadOnlyList<QuotationLineInput> inputs,
        IProductRepository productRepository,
        IProductPresentationRepository presentationRepository,
        IPromotionPricingService promotionPricingService,
        int tenantId,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        if (inputs.Count == 0)
        {
            throw new ArgumentException("La cotización debe tener al menos un producto.", nameof(inputs));
        }

        var ids = inputs.Select(input => input.IdProducto).Distinct().ToArray();
        var products = (await productRepository.GetByIdsAsync(ids, cancellationToken))
            .ToDictionary(product => product.Id);
        var lines = new List<QuotationLine>(inputs.Count);

        foreach (var input in inputs)
        {
            if (!products.TryGetValue(input.IdProducto, out var product))
            {
                throw new InvalidOperationException(
                    $"El producto {input.IdProducto} no existe o está inactivo.");
            }

            if (input.Quantity <= 0)
            {
                throw new ArgumentException(
                    $"La cantidad del producto {product.Name} debe ser mayor que cero.",
                    nameof(inputs));
            }

            if (input.UnitPrice < 0)
            {
                throw new ArgumentException(
                    $"El precio del producto {product.Name} es inválido.",
                    nameof(inputs));
            }

            var presentation = input.IdPresentacion is int presentationId
                ? await presentationRepository.GetByIdAsync(tenantId, presentationId, cancellationToken)
                : null;

            if (input.IdPresentacion is not null
                && (presentation is null || presentation.IdProducto != product.Id || !presentation.Activo))
            {
                throw new InvalidOperationException(
                    $"La presentación del producto {product.Name} no está disponible.");
            }

            var factorBase = presentation?.FactorBase ?? 1m;
            var baseQuantity = decimal.Round(
                input.Quantity * factorBase,
                4,
                MidpointRounding.AwayFromZero);

            var promotion = input.ApplyPromotion
                ? await promotionPricingService.ResolveAsync(
                    product.Id,
                    presentation?.Id,
                    presentation?.PrecioVenta ?? product.BasePrice,
                    cancellationToken)
                : null;

            var unitPrice = promotion is { HasPromotion: true }
                ? promotion.FinalPrice
                : input.UnitPrice;
            var linePromotionId = promotion is { HasPromotion: true }
                ? promotion.IdPromocion
                : input.IdPromocion;
            var linePromotionName = promotion is { HasPromotion: true }
                ? promotion.NombrePromocion ?? string.Empty
                : input.PromotionName ?? string.Empty;
            var linePromotionType = promotion is { HasPromotion: true }
                ? promotion.Tipo ?? string.Empty
                : input.PromotionType ?? string.Empty;
            var linePromotionValue = promotion is { HasPromotion: true }
                ? promotion.Porcentaje ?? promotion.Valor
                : input.PromotionValue;
            var linePromotionEnd = promotion is { HasPromotion: true }
                ? promotion.FechaFin
                : input.PromotionEndDate;

            var gross = decimal.Round(
                unitPrice * input.Quantity,
                2,
                MidpointRounding.AwayFromZero);
            var discount = decimal.Clamp(
                decimal.Round(input.DiscountAmount, 2, MidpointRounding.AwayFromZero),
                0m,
                gross);
            var taxable = decimal.Round(gross - discount, 2, MidpointRounding.AwayFromZero);
            var tax = decimal.Round(
                taxable * product.TaxRate / 100m,
                2,
                MidpointRounding.AwayFromZero);

            lines.Add(new QuotationLine
            {
                IdProducto = product.Id,
                Sku = product.Sku ?? string.Empty,
                Barcode = string.IsNullOrWhiteSpace(input.Barcode)
                    ? product.Barcode ?? string.Empty
                    : input.Barcode.Trim(),
                ProductName = product.Name,
                Quantity = input.Quantity,
                BaseQuantity = baseQuantity,
                IdPresentacion = presentation?.Id,
                PresentationName = presentation?.Nombre ?? string.Empty,
                FactorBase = factorBase,
                UnitOfMeasure = presentation?.Nombre ?? string.Empty,
                UnitPrice = unitPrice,
                Cost = product.BaseCost,
                DiscountAmount = discount,
                TaxName = product.TaxRate > 0 ? "IVA" : "No aplica",
                TaxAmount = tax,
                IdPromocion = linePromotionId,
                NombrePromocion = linePromotionName,
                TipoPromocion = linePromotionType,
                ValorPromocion = linePromotionValue,
                FinPromocion = linePromotionEnd
            });
        }

        return lines;
    }
}
