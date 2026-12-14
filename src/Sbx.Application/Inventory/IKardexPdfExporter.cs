namespace Sbx.Application.Inventory;

public interface IKardexPdfExporter
{
    byte[] Generate(KardexExportModel model);
}
