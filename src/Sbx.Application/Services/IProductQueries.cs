using Sbx.Application.Catalog;

namespace Sbx.Application.Services;

public interface IProductQueries
{
    Task<IReadOnlyList<ProductListItem>> SearchAsync(
        string? term,
        int take,
        CancellationToken cancellationToken,
        bool includeInactive = false,
        ProductSearchMode searchMode = ProductSearchMode.Default);
    Task<ProductSearchPage> SearchPageAsync(
        string? term,
        int skip,
        int take,
        string? sortBy,
        bool descending,
        CancellationToken cancellationToken,
        bool includeInactive = false,
        ProductSearchMode searchMode = ProductSearchMode.Default);
    Task<IReadOnlyList<ProductListItem>> SearchByNameSkuIdAsync(
        string? term,
        int take,
        CancellationToken cancellationToken,
        bool includeInactive = false);
    Task<IReadOnlyList<ProductListItem>> GetByIdsAsync(IReadOnlyList<int> ids, CancellationToken cancellationToken);
    Task<ProductBarcodeMatchDto?> FindByBarcodeAsync(string barcode, CancellationToken cancellationToken);
    Task<ProductBarcodeMatchDto?> FindByScanAsync(
        string code,
        ProductScanField fields,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<ProductListItem>> GetFavoriteProductsAsync(int take, CancellationToken cancellationToken);
    Task<ProductDetailsDto?> GetByIdAsync(int id, CancellationToken cancellationToken);
    Task<ProductListItem?> GetByIdIncludingInactiveAsync(int id, CancellationToken cancellationToken);
    Task<ProductFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken);
    Task<IReadOnlyList<ProductPresentationDto>> GetPresentationsAsync(
        int idProducto,
        bool includeInactive,
        CancellationToken cancellationToken);
    Task<decimal> GetCurrentStockAsync(int idTienda, int idProducto, CancellationToken cancellationToken);
    Task<IReadOnlyList<ProductLotDto>> GetLotsAsync(
        int idTienda,
        int idProducto,
        CancellationToken cancellationToken);
    Task<IReadOnlyList<ProductPackageComponentDto>> GetPackageComponentsAsync(
        int idProducto,
        CancellationToken cancellationToken);
}
