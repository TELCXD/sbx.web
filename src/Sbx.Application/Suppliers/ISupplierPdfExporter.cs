namespace Sbx.Application.Suppliers;

public interface ISupplierPdfExporter
{
    byte[] Generate(SupplierExportModel model);
}
