namespace Sbx.Application.Inventory;

public interface IInventoryMovementExcelExporter
{
    byte[] Generate(InventoryMovementExportModel model);
}
