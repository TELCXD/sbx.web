namespace Sbx.Application.Inventory;

public interface IKardexRepository
{
    Task<InventoryKardexResult> GetKardexAsync(
        int tenantId,
        int idTienda,
        int idProducto,
        DateTime? from,
        DateTime? to,
        bool ascending,
        int maxRows,
        CancellationToken cancellationToken);
}
