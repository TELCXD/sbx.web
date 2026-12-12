namespace Sbx.Application.Catalog;

public interface IProductImportService
{
    byte[] GenerateTemplate();

    Task<ProductImportPreview> ValidateAsync(
        Stream stream,
        CancellationToken cancellationToken);

    Task<ProductImportResult> ImportAsync(
        ProductImportPreview preview,
        int idTienda,
        CancellationToken cancellationToken);
}
