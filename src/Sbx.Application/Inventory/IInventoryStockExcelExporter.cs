namespace Sbx.Application.Inventory;

public interface IInventoryStockExcelExporter
{
    byte[] Generate(InventoryStockExportModel model);
}
