namespace Sbx.Application.Inventory;

public interface IInventoryStockPdfExporter
{
    byte[] Generate(InventoryStockExportModel model);
}
