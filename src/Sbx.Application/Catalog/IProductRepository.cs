using Sbx.Application.Catalog;
using Sbx.Domain.Catalog;

namespace Sbx.Application.Catalog;

public sealed record ProductPage(
    IReadOnlyList<Product> Items,
    int TotalCount);

public interface IProductRepository
{
    Task<IReadOnlyList<Product>> SearchAsync(
        string? term,
        int take,
        CancellationToken cancellationToken,
        bool includeInactive = false,
        ProductSearchMode searchMode = ProductSearchMode.Default);
    Task<ProductPage> SearchPageAsync(
        string? term,
        int skip,
        int take,
        string? sortBy,
        bool descending,
        int idTienda,
        CancellationToken cancellationToken,
        bool includeInactive = false,
        ProductSearchMode searchMode = ProductSearchMode.Default)
        => throw new NotSupportedException();
    Task<IReadOnlyList<Product>> SearchByNameSkuIdAsync(
        string? term,
        int take,
        CancellationToken cancellationToken,
        bool includeInactive = false)
        => throw new NotSupportedException();
    Task<IReadOnlyList<Product>> GetTopSellingAsync(int idTienda, int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyList<int> ids, CancellationToken cancellationToken);
    Task<Product?> GetByIdIncludingInactiveAsync(int id, CancellationToken cancellationToken)
        => throw new NotSupportedException();
    Task<Product?> GetByBarcodeAsync(string barcode, CancellationToken cancellationToken);
    Task<Product?> GetBySkuAsync(string sku, CancellationToken cancellationToken)
        => Task.FromResult<Product?>(null);
    Task<int> CreateAsync(
        ProductWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
    Task<bool> UpdateAsync(
        int id,
        ProductWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
    Task<bool> SoftDeleteAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
    Task<bool> RestoreAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
    Task<PricingData> GetPricingDataAsync(int idProducto, int? idCliente, CancellationToken cancellationToken);
    Task<ProductFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken);
}
