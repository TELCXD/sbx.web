using Sbx.Application.Catalog;
using Sbx.Domain.Catalog;

namespace Sbx.UnitTests;

internal sealed class NoopProductRepository(string? existingBarcode = null) : IProductRepository
{
    public Task<IReadOnlyList<Product>> SearchAsync(
        string? term,
        int take,
        CancellationToken cancellationToken,
        bool includeInactive = false,
        ProductSearchMode searchMode = ProductSearchMode.Default)
        => Task.FromResult<IReadOnlyList<Product>>([]);

    public Task<IReadOnlyList<Product>> GetTopSellingAsync(
        int idTienda,
        int take,
        CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<Product>>([]);

    public Task<IReadOnlyList<Product>> GetByIdsAsync(
        IReadOnlyList<int> ids,
        CancellationToken cancellationToken)
        => Task.FromResult<IReadOnlyList<Product>>([]);

    public Task<Product?> GetByBarcodeAsync(string barcode, CancellationToken cancellationToken)
        => Task.FromResult(
            existingBarcode is not null
            && string.Equals(existingBarcode, barcode, StringComparison.OrdinalIgnoreCase)
                ? new Product { Id = 99, Name = "Otro producto", Barcode = existingBarcode }
                : null);

    public Task<int> CreateAsync(
        ProductWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
        => throw new NotSupportedException();

    public Task<bool> UpdateAsync(
        int id,
        ProductWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
        => throw new NotSupportedException();

    public Task<bool> SoftDeleteAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
        => throw new NotSupportedException();

    public Task<bool> RestoreAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
        => throw new NotSupportedException();

    public Task<PricingData> GetPricingDataAsync(
        int idProducto,
        int? idCliente,
        CancellationToken cancellationToken)
        => throw new NotSupportedException();

    public Task<ProductFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
        => throw new NotSupportedException();
}
