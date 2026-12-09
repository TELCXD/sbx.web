using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public interface IInventoryAlertQueries
{
    Task<InventoryAlertResult> GetAsync(
        int idTienda,
        InventoryAlertFilter filter,
        CancellationToken cancellationToken);
}

public sealed class InventoryAlertQueries(
    IInventoryAlertRepository repository,
    ICurrentUser currentUser,
    IClock clock) : IInventoryAlertQueries
{
    public async Task<InventoryAlertResult> GetAsync(
        int idTienda,
        InventoryAlertFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        PermissionGuard.Ensure(currentUser, "inventario", "read");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        var normalized = filter with
        {
            DaysToExpire = Math.Clamp(filter.DaysToExpire, 1, 3650),
            Term = string.IsNullOrWhiteSpace(filter.Term) ? null : filter.Term.Trim()
        };

        var today = (await clock.TodayAsync(cancellationToken))
            .ToDateTime(TimeOnly.MinValue);
        var snapshot = await repository.GetAsync(
            tenantId,
            idTienda,
            today,
            normalized,
            cancellationToken);

        var summary = new InventoryAlertSummary(
            snapshot.StockAlerts.Count(item => item.Status == InventoryAlertStatuses.OutOfStock),
            snapshot.StockAlerts.Count(item => item.Status == InventoryAlertStatuses.LowStock),
            snapshot.StockAlerts.Count(item => item.Status == InventoryAlertStatuses.OverStock),
            snapshot.ExpirationAlerts.Count(item => item.Status == InventoryAlertStatuses.ExpiringSoon),
            snapshot.ExpirationAlerts.Count(item => item.Status == InventoryAlertStatuses.Expired));

        var stockAlerts = normalized.Type switch
        {
            InventoryAlertType.OutOfStock => snapshot.StockAlerts
                .Where(item => item.Status == InventoryAlertStatuses.OutOfStock)
                .ToList(),
            InventoryAlertType.LowStock => snapshot.StockAlerts
                .Where(item => item.Status == InventoryAlertStatuses.LowStock)
                .ToList(),
            InventoryAlertType.OverStock => snapshot.StockAlerts
                .Where(item => item.Status == InventoryAlertStatuses.OverStock)
                .ToList(),
            InventoryAlertType.All => snapshot.StockAlerts,
            _ => []
        };

        var expirationAlerts = normalized.Type switch
        {
            InventoryAlertType.ExpiringSoon => snapshot.ExpirationAlerts
                .Where(item => item.Status == InventoryAlertStatuses.ExpiringSoon)
                .ToList(),
            InventoryAlertType.Expired => snapshot.ExpirationAlerts
                .Where(item => item.Status == InventoryAlertStatuses.Expired)
                .ToList(),
            InventoryAlertType.All => snapshot.ExpirationAlerts,
            _ => []
        };

        return new InventoryAlertResult(summary, stockAlerts, expirationAlerts);
    }
}
