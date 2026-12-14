namespace Sbx.Application.Inventory;

public interface IKardexExcelExporter
{
    byte[] Generate(KardexExportModel model);
}
