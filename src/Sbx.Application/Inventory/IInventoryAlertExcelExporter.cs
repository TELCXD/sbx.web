namespace Sbx.Application.Inventory;

public interface IInventoryAlertExcelExporter
{
    byte[] Generate(InventoryAlertExportModel model);
}
