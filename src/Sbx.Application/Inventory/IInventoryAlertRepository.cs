namespace Sbx.Application.Inventory;

public interface IInventoryAlertRepository
{
    Task<InventoryAlertSnapshot> GetAsync(
        int tenantId,
        int idTienda,
        DateTime today,
        InventoryAlertFilter filter,
        CancellationToken cancellationToken);
}
