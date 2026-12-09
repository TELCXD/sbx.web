namespace Sbx.Application.Suppliers;

public interface ISupplierExcelExporter
{
    byte[] Generate(SupplierExportModel model);
}
