namespace Sbx.Application.Inventory;

public interface IInventoryAlertPdfExporter
{
    byte[] Generate(InventoryAlertExportModel model);
}
