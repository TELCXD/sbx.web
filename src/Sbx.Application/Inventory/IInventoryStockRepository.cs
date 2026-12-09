namespace Sbx.Application.Inventory;

public interface IInventoryStockRepository
{
    Task<IReadOnlyList<InventoryStockSummaryItem>> GetStockSummaryAsync(
        int tenantId,
        int idTienda,
        string? term,
        int? idProducto,
        CancellationToken cancellationToken);
}
