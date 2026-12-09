namespace Sbx.Application.Catalog;

public interface IProductPdfExporter
{
    byte[] Generate(ProductExportModel model);
}
