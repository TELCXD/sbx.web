namespace Sbx.Application.Catalog;

public interface IProductExcelExporter
{
    byte[] Generate(ProductExportModel model);
}
