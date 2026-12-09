namespace Sbx.Application.Inventory;

public interface IInventoryMovementPdfExporter
{
    byte[] Generate(InventoryMovementExportModel model);
}
