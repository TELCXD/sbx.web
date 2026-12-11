using Sbx.Application.Catalog;
using Sbx.Domain.Catalog;

namespace Sbx.Application.Catalog;

public interface IProductRepository
{
    Task<IReadOnlyList<Product>> SearchAsync(
        string? term,
        int take,
        CancellationToken cancellationToken,
        bool includeInactive = false);
    Task<IReadOnlyList<Product>> GetTopSellingAsync(int idTienda, int take, CancellationToken cancellationToken);
    Task<IReadOnlyList<Product>> GetByIdsAsync(IReadOnlyList<int> ids, CancellationToken cancellationToken);
    Task<Product?> GetByIdIncludingInactiveAsync(int id, CancellationToken cancellationToken)
        => throw new NotSupportedException();
    Task<Product?> GetByBarcodeAsync(string barcode, CancellationToken cancellationToken);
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
