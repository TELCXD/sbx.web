using System.Globalization;
using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Inventory;
using Sbx.Application.Promotions;
using Sbx.Domain.Catalog;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public sealed class ProductQueries(
    IProductRepository repository,
    IProductPresentationRepository presentationRepository,
    IPromotionPricingService promotionPricingService,
    IStockRepository stockRepository,
    ICurrentUser currentUser,
    IProductPackageRepository? packageRepository = null) : IProductQueries
{
    public async Task<IReadOnlyList<ProductListItem>> SearchAsync(
        string? term,
        int take,
        CancellationToken cancellationToken,
        bool includeInactive = false,
        ProductSearchMode searchMode = ProductSearchMode.Default)
    {
        var products = await repository.SearchAsync(
            term,
            Math.Clamp(take, 1, 5000),
            cancellationToken,
            includeInactive,
            searchMode);
        return await WithCurrentStoreStockAsync(products, cancellationToken);
    }

    public async Task<IReadOnlyList<ProductListItem>> SearchByNameSkuIdAsync(
        string? term,
        int take,
        CancellationToken cancellationToken,
        bool includeInactive = false)
    {
        var products = await repository.SearchByNameSkuIdAsync(
            term,
            Math.Clamp(take, 1, 5000),
            cancellationToken,
            includeInactive);
        return await WithCurrentStoreStockAsync(products, cancellationToken);
    }

    public async Task<ProductSearchPage> SearchPageAsync(
        string? term,
        int skip,
        int take,
        string? sortBy,
        bool descending,
        CancellationToken cancellationToken,
        bool includeInactive = false,
        ProductSearchMode searchMode = ProductSearchMode.Default)
    {
        var idTienda = currentUser.IdTienda
            ?? throw new InvalidOperationException("No hay tienda activa para el usuario.");
        var page = await repository.SearchPageAsync(
            term,
            Math.Max(skip, 0),
            Math.Clamp(take, 1, 200),
            sortBy,
            descending,
            idTienda,
            cancellationToken,
            includeInactive,
            searchMode);
        var items = await WithCurrentStoreStockAsync(page.Items, cancellationToken);
        return new ProductSearchPage(items, page.TotalCount);
    }

    public async Task<ProductBarcodeMatchDto?> FindByBarcodeAsync(
        string barcode,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(barcode))
        {
            return null;
        }

        var code = barcode.Trim();
        var product = await repository.GetByBarcodeAsync(code, cancellationToken);
        if (product is not null)
        {
            var products = await WithCurrentStoreStockAsync([product], cancellationToken);
            var presentations = await GetPresentationsAsync(
                product.Id,
                includeInactive: false,
                cancellationToken);

            return new ProductBarcodeMatchDto(
                products[0],
                SelectPrincipal(presentations),
                code);
        }

        var tenantId = TenantScope.GetTenantId(currentUser);
        var matches = await presentationRepository.GetByBarcodeAsync(
            tenantId,
            code,
            cancellationToken);
        if (matches.Count == 0)
        {
            return null;
        }

        var ordered = matches
            .OrderByDescending(item => item.EsPrincipal)
            .ThenBy(item => item.EsBase ? 0 : 1)
            .ThenBy(item => item.FactorBase)
            .ThenBy(item => item.Id)
            .ToList();
        var selected = ordered[0];
        var productsById = await repository.GetByIdsAsync([selected.IdProducto], cancellationToken);
        if (productsById.Count == 0)
        {
            return null;
        }

        var enriched = await WithCurrentStoreStockAsync(productsById, cancellationToken);
        var ambiguous = ordered
            .Select(item => item.IdProducto)
            .Distinct()
            .Count() > 1;

        return new ProductBarcodeMatchDto(
            enriched[0],
            selected,
            code,
            ambiguous);
    }

    public async Task<ProductBarcodeMatchDto?> FindByScanAsync(
        string code,
        ProductScanField fields,
        CancellationToken cancellationToken)
    {
        if (fields == ProductScanField.None || string.IsNullOrWhiteSpace(code))
        {
            return null;
        }

        var normalized = code.Trim();
        if (normalized.StartsWith('#'))
        {
            var criteria = ProductSearchCriteriaParser.Parse(normalized, ProductSearchMode.Id);
            if (criteria.IsInvalid || criteria.IdTerm is not int explicitId)
            {
                return null;
            }

            var explicitProducts = await repository.GetByIdsAsync([explicitId], cancellationToken);
            var explicitProduct = explicitProducts.FirstOrDefault();
            return explicitProduct is null
                ? null
                : await BuildFallbackMatchAsync(
                    explicitProduct,
                    ProductScanSource.Id,
                    cancellationToken);
        }

        if (fields.HasFlag(ProductScanField.Barcode))
        {
            var barcodeMatch = await FindByBarcodeAsync(normalized, cancellationToken);
            if (barcodeMatch is not null)
            {
                return barcodeMatch;
            }
        }

        if (fields.HasFlag(ProductScanField.Sku))
        {
            var product = await repository.GetBySkuAsync(normalized, cancellationToken);
            if (product is not null)
            {
                return await BuildFallbackMatchAsync(
                    product,
                    ProductScanSource.Sku,
                    cancellationToken);
            }
        }

        if (!fields.HasFlag(ProductScanField.Id)
            || !int.TryParse(
                normalized,
                NumberStyles.None,
                CultureInfo.InvariantCulture,
                out var id)
            || id <= 0)
        {
            return null;
        }

        var products = await repository.GetByIdsAsync([id], cancellationToken);
        var productById = products.FirstOrDefault();
        return productById is null
            ? null
            : await BuildFallbackMatchAsync(
                productById,
                ProductScanSource.Id,
                cancellationToken);
    }

    private async Task<ProductBarcodeMatchDto> BuildFallbackMatchAsync(
        Product product,
        ProductScanSource source,
        CancellationToken cancellationToken)
    {
        var products = await WithCurrentStoreStockAsync([product], cancellationToken);
        var presentations = await GetPresentationsAsync(
            product.Id,
            includeInactive: false,
            cancellationToken);
        var presentation = SelectPrincipal(presentations);
        var barcode = presentation?.CodigoBarras ?? product.Barcode ?? string.Empty;
        return new ProductBarcodeMatchDto(
            products[0],
            presentation,
            barcode,
            IsAmbiguous: false,
            Source: source);
    }

    private static ProductPresentationDto? SelectPrincipal(
        IReadOnlyList<ProductPresentationDto> presentations)
        => presentations.FirstOrDefault(item => item.EsPrincipal)
            ?? presentations.FirstOrDefault(item => item.EsBase)
            ?? presentations.FirstOrDefault();

    public async Task<IReadOnlyList<ProductListItem>> GetByIdsAsync(
        IReadOnlyList<int> ids,
        CancellationToken cancellationToken)
    {
        var products = await repository.GetByIdsAsync(ids, cancellationToken);
        return await WithCurrentStoreStockAsync(products, cancellationToken);
    }

    public async Task<IReadOnlyList<ProductListItem>> GetFavoriteProductsAsync(
        int take,
        CancellationToken cancellationToken)
    {
        var idTienda = currentUser.IdTienda
            ?? throw new InvalidOperationException("No hay tienda activa para el usuario.");
        var products = await repository.GetTopSellingAsync(
            idTienda,
            Math.Clamp(take, 1, 14),
            cancellationToken);
        return await WithCurrentStoreStockAsync(products, cancellationToken);
    }

    private async Task<IReadOnlyList<ProductListItem>> WithCurrentStoreStockAsync(
        IReadOnlyList<Product> products,
        CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        var idTienda = currentUser.IdTienda
            ?? throw new InvalidOperationException("No hay tienda activa para el usuario.");
        var ids = products.Select(product => product.Id).Distinct().ToArray();
        var stocks = await stockRepository.GetStockByProductIdsAsync(idTienda, ids, cancellationToken);
        var principals = await presentationRepository.GetPrincipalByProductIdsAsync(
            TenantScope.GetTenantId(currentUser),
            ids,
            cancellationToken);

        return products.Select(product =>
        {
            principals.TryGetValue(product.Id, out var principal);
            return new ProductListItem(
                product.Id,
                product.Sku,
                product.Barcode,
                product.Name,
                product.TipoProducto,
                product.BasePrice,
                product.BaseCost,
                product.TaxRate,
                product.IsInventoryTracked,
                stocks.TryGetValue(product.Id, out var stock) ? stock : 0m,
                product.SaleType,
                principal?.Nombre,
                principal?.PrecioVenta,
                principal?.FactorBase ?? 1m,
                product.Activo,
                product.DeletedAt);
        }).ToList();
    }

    public async Task<ProductDetailsDto?> GetByIdAsync(int id, CancellationToken cancellationToken)
    {
        var products = await repository.GetByIdsAsync([id], cancellationToken);
        var product = products.FirstOrDefault();
        if (product is null)
        {
            return null;
        }

        return new ProductDetailsDto(
            product.Id,
            product.Sku,
            product.Barcode,
            product.Name,
            product.TipoProducto,
            product.BaseCost,
            product.BasePrice,
            product.TaxRate,
            product.IsInventoryTracked,
            product.IdCategory,
            product.IdBrand,
            product.IdUnit,
            product.IdTribute,
            product.CreationDate,
            product.UpdateDate,
            product.IdUserAction,
            product.Activo,
            product.DeletedAt,
            product.SaleType,
            product.StockMinimo,
            product.StockMaximo);
    }

    public async Task<ProductListItem?> GetByIdIncludingInactiveAsync(
        int id,
        CancellationToken cancellationToken)
    {
        var product = await repository.GetByIdIncludingInactiveAsync(id, cancellationToken);
        if (product is null)
        {
            return null;
        }

        var items = await WithCurrentStoreStockAsync([product], cancellationToken);
        return items.FirstOrDefault();
    }

    public Task<ProductFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
        => repository.GetFormOptionsAsync(cancellationToken);

    public async Task<IReadOnlyList<ProductPresentationDto>> GetPresentationsAsync(
        int idProducto,
        bool includeInactive,
        CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.GetTenantId(currentUser);
        var presentations = await presentationRepository.GetByProductAsync(
            tenantId,
            idProducto,
            includeInactive,
            cancellationToken);

        if (presentations.Count == 0)
        {
            return presentations;
        }

        var promotions = await promotionPricingService.ResolveForProductAsync(
            idProducto,
            presentations,
            cancellationToken);

        return presentations
            .Select(presentation =>
            {
                if (!promotions.TryGetValue(presentation.Id, out var promotion)
                    || !promotion.HasPromotion)
                {
                    return presentation;
                }

                return presentation with
                {
                    PromotionPrice = promotion.FinalPrice,
                    PromotionName = promotion.NombrePromocion,
                    IdPromotion = promotion.IdPromocion,
                    PromotionType = promotion.Tipo,
                    PromotionValue = promotion.Porcentaje ?? promotion.Valor,
                    PromotionEndDate = promotion.FechaFin?.ToDateTime(TimeOnly.MinValue)
                };
            })
            .ToList();
    }

    public Task<decimal> GetCurrentStockAsync(
        int idTienda,
        int idProducto,
        CancellationToken cancellationToken)
    {
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        return stockRepository.GetStockAsync(idTienda, idProducto, cancellationToken);
    }

    public async Task<IReadOnlyList<ProductLotDto>> GetLotsAsync(
        int idTienda,
        int idProducto,
        CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        var lots = await stockRepository.GetLotsAsync(
            idTienda,
            idProducto,
            cancellationToken);
        return lots
            .Select(lot => new ProductLotDto(
                lot.Lot,
                lot.Expiration,
                lot.Available,
                lot.Cost))
            .ToList();
    }

    public async Task<IReadOnlyList<ProductPackageComponentDto>> GetPackageComponentsAsync(
        int idProducto,
        CancellationToken cancellationToken)
    {
        if (packageRepository is null)
        {
            return [];
        }

        return await packageRepository.GetComponentsAsync(
            TenantScope.GetTenantId(currentUser),
            idProducto,
            cancellationToken);
    }
}
