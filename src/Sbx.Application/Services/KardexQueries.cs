using Sbx.Application.Abstractions;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Inventory;

public sealed class KardexQueries(
    IKardexRepository repository,
    ICurrentUser currentUser) : IKardexQueries
{
    public const int MaxRows = 5000;

    public async Task<InventoryKardexResult> GetKardexAsync(
        int idTienda,
        int idProducto,
        DateTime? from,
        DateTime? to,
        bool ascending,
        CancellationToken cancellationToken)
    {
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        if (from is not null && to is not null && from > to)
        {
            throw new ArgumentException("La fecha inicial no puede ser mayor que la fecha final.");
        }

        return await repository.GetKardexAsync(
            TenantScope.GetTenantId(currentUser),
            idTienda,
            idProducto,
            from,
            to,
            ascending,
            MaxRows,
            cancellationToken);
    }
}
