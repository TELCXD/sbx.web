using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public interface IInventoryQueries
{
    Task<IReadOnlyList<InventoryMovementListItem>> GetMovementsAsync(
        int idTienda,
        StockMovementType? tipo,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken,
        int? idProducto = null);

    Task<IReadOnlyList<InventoryMovementTypeOption>> GetMovementTypesAsync(
        StockMovementType tipo,
        CancellationToken cancellationToken);
}

public sealed class InventoryQueries(
    IStockRepository repository,
    ICurrentUser currentUser) : IInventoryQueries
{
    public async Task<IReadOnlyList<InventoryMovementListItem>> GetMovementsAsync(
        int idTienda,
        StockMovementType? tipo,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken,
        int? idProducto = null)
    {
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);
        var movements = await repository.GetMovementsAsync(
            idTienda,
            currentUser.IsAdmin ? null : currentUser.UserId,
            tipo,
            term,
            from,
            to,
            Math.Clamp(take, 1, 500),
            cancellationToken);

        return idProducto is int productId
            ? movements.Where(movement => movement.IdProducto == productId).ToList()
            : movements;
    }

    public Task<IReadOnlyList<InventoryMovementTypeOption>> GetMovementTypesAsync(
        StockMovementType tipo,
        CancellationToken cancellationToken)
        => repository.GetMovementTypesAsync(tipo, cancellationToken);
}
