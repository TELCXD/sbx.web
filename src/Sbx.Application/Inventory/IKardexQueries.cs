namespace Sbx.Application.Inventory;

public interface IKardexQueries
{
    Task<InventoryKardexResult> GetKardexAsync(
        int idTienda,
        int idProducto,
        DateTime? from,
        DateTime? to,
        bool ascending,
        CancellationToken cancellationToken);
}
