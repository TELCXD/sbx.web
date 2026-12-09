using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public interface IInventoryStockQueries
{
    Task<InventoryStockSummaryResult> GetStockSummaryAsync(
        int idTienda,
        string? term,
        int? idProducto,
        CancellationToken cancellationToken);
}

public sealed class InventoryStockQueries(
    IInventoryStockRepository repository,
    ICurrentUser currentUser) : IInventoryStockQueries
{
    public async Task<InventoryStockSummaryResult> GetStockSummaryAsync(
        int idTienda,
        string? term,
        int? idProducto,
        CancellationToken cancellationToken)
    {
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        var items = (await repository.GetStockSummaryAsync(
                tenantId,
                idTienda,
                string.IsNullOrWhiteSpace(term) ? null : term.Trim(),
                idProducto,
                cancellationToken))
            .OrderBy(item => item.Category)
            .ThenBy(item => item.ProductName)
            .ToList();

        var categoryTotals = items
            .GroupBy(item => item.Category)
            .Select(group => new InventoryStockCategoryTotal(
                group.Key,
                group.Count(),
                group.Sum(item => item.Stock)))
            .OrderBy(total => total.Category)
            .ToList();

        var unitTotals = items
            .GroupBy(item => item.UnitName)
            .Select(group => new InventoryStockUnitTotal(
                group.Key,
                group.Sum(item => item.Stock)))
            .OrderBy(total => total.UnitName)
            .ToList();

        return new InventoryStockSummaryResult(
            items,
            categoryTotals,
            unitTotals,
            items.Count);
    }
}
