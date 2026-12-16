namespace Sbx.Application.Catalog;

public interface IProductStockImportService
{
    byte[] GenerateTemplate();

    Task<ProductStockImportPreview> ValidateAsync(
        Stream stream,
        int idTienda,
        CancellationToken cancellationToken);

    Task<ProductStockImportResult> ImportAsync(
        ProductStockImportPreview preview,
        int idTienda,
        CancellationToken cancellationToken);
}
