using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Catalog;

public interface IProductCommands
{
    Task<int> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken);
    Task UpdateAsync(int id, UpdateProductRequest request, CancellationToken cancellationToken);
    Task DeleteAsync(int id, CancellationToken cancellationToken);
    Task RestoreAsync(int id, CancellationToken cancellationToken);
}

public sealed class ProductCommands(
    IProductRepository repository,
    IClock clock,
    ICurrentUser currentUser) : IProductCommands
{
    private const decimal MaxDecimal = 99999999.99m;

    public async Task<int> CreateAsync(
        CreateProductRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "productos", "create");
        _ = TenantScope.GetTenantId(currentUser);
        Validate(request);

        return await repository.CreateAsync(
            Normalize(request),
            GetUserId(),
            await clock.NowAsync(cancellationToken),
            cancellationToken);
    }

    public async Task UpdateAsync(
        int id,
        UpdateProductRequest request,
        CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            throw new ArgumentException("El id del producto debe ser mayor que cero.", nameof(id));
        }

        ArgumentNullException.ThrowIfNull(request);
        PermissionGuard.Ensure(currentUser, "productos", "update");
        _ = TenantScope.GetTenantId(currentUser);
        Validate(request);

        var updated = await repository.UpdateAsync(
            id,
            Normalize(request),
            GetUserId(),
            await clock.NowAsync(cancellationToken),
            cancellationToken);
        if (!updated)
        {
            throw new InvalidOperationException("El producto no existe o ya fue eliminado.");
        }
    }

    public async Task DeleteAsync(int id, CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            throw new ArgumentException("El id del producto debe ser mayor que cero.", nameof(id));
        }

        _ = TenantScope.GetTenantId(currentUser);
        PermissionGuard.Ensure(currentUser, "productos", "delete");
        var deleted = await repository.SoftDeleteAsync(id, GetUserId(), await clock.NowAsync(cancellationToken), cancellationToken);
        if (!deleted)
        {
            throw new InvalidOperationException("El producto no existe o ya fue eliminado.");
        }
    }

    public async Task RestoreAsync(int id, CancellationToken cancellationToken)
    {
        if (id <= 0)
        {
            throw new ArgumentException("El id del producto debe ser mayor que cero.", nameof(id));
        }

        _ = TenantScope.GetTenantId(currentUser);
        PermissionGuard.Ensure(currentUser, "productos", "delete");
        var restored = await repository.RestoreAsync(
            id,
            GetUserId(),
            await clock.NowAsync(cancellationToken),
            cancellationToken);
        if (!restored)
        {
            throw new InvalidOperationException("El producto no existe o ya está activo.");
        }
    }

    private int GetUserId()
        => currentUser.UserId ?? throw new InvalidOperationException("No hay usuario autenticado.");

    private static void Validate(ProductWriteRequest request)
    {
        if (string.IsNullOrWhiteSpace(request.Name))
        {
            throw new ArgumentException("El nombre del producto es obligatorio.", nameof(request));
        }

        if (request.Name.Trim().Length > 200)
        {
            throw new ArgumentException("El nombre no puede superar 200 caracteres.", nameof(request));
        }

        if (NormalizeOrNull(request.Sku)?.Length > 50)
        {
            throw new ArgumentException("El SKU no puede superar 50 caracteres.", nameof(request));
        }

        if (NormalizeOrNull(request.Barcode)?.Length > 50)
        {
            throw new ArgumentException("El código de barras no puede superar 50 caracteres.", nameof(request));
        }

        _ = NormalizeProductType(request.TipoProducto, nameof(request));
        _ = NormalizeSaleType(request.SaleType, nameof(request));

        if (request.BaseCost < 0 || request.BaseCost > MaxDecimal)
        {
            throw new ArgumentException("El costo de la unidad debe estar entre 0 y 99,999,999.99.", nameof(request));
        }

        if (request.BasePrice < 0 || request.BasePrice > MaxDecimal)
        {
            throw new ArgumentException("El precio de la unidad debe estar entre 0 y 99,999,999.99.", nameof(request));
        }

        if (request.TaxRate < 0 || request.TaxRate > 100)
        {
            throw new ArgumentException("El impuesto debe estar entre 0 y 100.", nameof(request));
        }

        if (request.StockMinimo < 0 || request.StockMinimo > MaxDecimal)
        {
            throw new ArgumentException(
                "El stock mínimo debe estar entre 0 y 99,999,999.99.",
                nameof(request));
        }

        if (request.StockMaximo < 0 || request.StockMaximo > MaxDecimal)
        {
            throw new ArgumentException(
                "El stock máximo debe estar entre 0 y 99,999,999.99.",
                nameof(request));
        }

        if (request.StockMaximo > 0 && request.StockMaximo < request.StockMinimo)
        {
            throw new ArgumentException(
                "El stock máximo debe ser mayor o igual al stock mínimo.",
                nameof(request));
        }

        ValidateOptionalId(request.IdCategory, "categoría", nameof(request));
        ValidateOptionalId(request.IdBrand, "marca", nameof(request));
        ValidateOptionalId(request.IdUnit, "unidad de medida", nameof(request));
        ValidateOptionalId(request.IdTribute, "tributo", nameof(request));
    }

    private static void ValidateOptionalId(int? id, string name, string parameterName)
    {
        if (id is <= 0)
        {
            throw new ArgumentException($"El id de {name} debe ser mayor que cero.", parameterName);
        }
    }

    private static ProductWriteRequest Normalize(ProductWriteRequest request)
        => new(
            NormalizeOrNull(request.Sku),
            NormalizeOrNull(request.Barcode),
            request.Name.Trim(),
            NormalizeProductType(request.TipoProducto, nameof(request)),
            request.BaseCost,
            request.BasePrice,
            request.TaxRate,
            request.IsInventoryTracked,
            request.IdCategory,
            request.IdBrand,
            request.IdUnit,
            request.IdTribute,
            NormalizeSaleType(request.SaleType, nameof(request)),
            request.StockMinimo,
            request.StockMaximo);

    private static string NormalizeProductType(string? value, string parameterName)
    {
        var trimmed = value?.Trim();
        if (string.Equals(trimmed, ProductTypes.Individual, StringComparison.OrdinalIgnoreCase))
        {
            return ProductTypes.Individual;
        }

        if (string.Equals(trimmed, ProductTypes.Grupo, StringComparison.OrdinalIgnoreCase))
        {
            return ProductTypes.Grupo;
        }

        if (string.Equals(trimmed, ProductTypes.Paquete, StringComparison.OrdinalIgnoreCase))
        {
            return ProductTypes.Paquete;
        }

        throw new ArgumentException(
            "El tipo de producto debe ser Individual, Grupo o Paquete.",
            parameterName);
    }

    private static string NormalizeSaleType(string? value, string parameterName)
    {
        var trimmed = value?.Trim();
        if (string.Equals(trimmed, "PESO", StringComparison.OrdinalIgnoreCase))
        {
            return "PESO";
        }

        if (string.IsNullOrWhiteSpace(trimmed)
            || string.Equals(trimmed, "UNIDAD", StringComparison.OrdinalIgnoreCase))
        {
            return "UNIDAD";
        }

        throw new ArgumentException("La forma de venta debe ser Unidad o Peso.", parameterName);
    }

    private static string? NormalizeOrNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}
