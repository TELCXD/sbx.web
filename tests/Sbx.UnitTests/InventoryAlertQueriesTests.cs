using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Application.Services;

namespace Sbx.UnitTests;

public class InventoryAlertQueriesTests
{
    [Fact]
    public async Task GetAsync_ReturnsSummaryAndAllAlerts()
    {
        var repository = new FakeInventoryAlertRepository
        {
            Snapshot = Snapshot()
        };
        var service = new InventoryAlertQueries(
            repository,
            new FakeCurrentUser(),
            new FakeClock());

        var result = await service.GetAsync(
            1,
            new InventoryAlertFilter(InventoryAlertType.All),
            CancellationToken.None);

        Assert.Equal(1, result.Summary.OutOfStock);
        Assert.Equal(1, result.Summary.LowStock);
        Assert.Equal(1, result.Summary.OverStock);
        Assert.Equal(1, result.Summary.ExpiringSoon);
        Assert.Equal(1, result.Summary.Expired);
        Assert.Equal(3, result.StockAlerts.Count);
        Assert.Equal(2, result.ExpirationAlerts.Count);
        Assert.Equal(new DateTime(2026, 12, 5), repository.LastToday);
        Assert.Equal(1, repository.LastTenantId);
        Assert.Equal(1, repository.LastIdTienda);
    }

    [Fact]
    public async Task GetAsync_WithLowStockFilter_ReturnsOnlyLowStock()
    {
        var service = new InventoryAlertQueries(
            new FakeInventoryAlertRepository { Snapshot = Snapshot() },
            new FakeCurrentUser(),
            new FakeClock());

        var result = await service.GetAsync(
            1,
            new InventoryAlertFilter(InventoryAlertType.LowStock),
            CancellationToken.None);

        var item = Assert.Single(result.StockAlerts);
        Assert.Equal(InventoryAlertStatuses.LowStock, item.Status);
        Assert.Empty(result.ExpirationAlerts);
        Assert.Equal(1, result.Summary.OutOfStock);
    }

    [Fact]
    public async Task GetAsync_WithExpiringFilter_ReturnsOnlyExpiringSoon()
    {
        var service = new InventoryAlertQueries(
            new FakeInventoryAlertRepository { Snapshot = Snapshot() },
            new FakeCurrentUser(),
            new FakeClock());

        var result = await service.GetAsync(
            1,
            new InventoryAlertFilter(InventoryAlertType.ExpiringSoon),
            CancellationToken.None);

        var item = Assert.Single(result.ExpirationAlerts);
        Assert.Equal(InventoryAlertStatuses.ExpiringSoon, item.Status);
        Assert.Empty(result.StockAlerts);
    }

    [Fact]
    public async Task GetAsync_ClampsExpirationDaysAndNormalizesTerm()
    {
        var repository = new FakeInventoryAlertRepository
        {
            Snapshot = new InventoryAlertSnapshot([], [])
        };
        var service = new InventoryAlertQueries(
            repository,
            new FakeCurrentUser(),
            new FakeClock());

        await service.GetAsync(
            1,
            new InventoryAlertFilter(InventoryAlertType.All, 0, "  lampara  "),
            CancellationToken.None);

        Assert.Equal(1, repository.LastFilter?.DaysToExpire);
        Assert.Equal("lampara", repository.LastFilter?.Term);
    }

    [Fact]
    public async Task GetAsync_ForwardsIdProductoFilter()
    {
        var repository = new FakeInventoryAlertRepository
        {
            Snapshot = new InventoryAlertSnapshot([], [])
        };
        var service = new InventoryAlertQueries(
            repository,
            new FakeCurrentUser(),
            new FakeClock());

        await service.GetAsync(
            1,
            new InventoryAlertFilter(InventoryAlertType.All, 30, null, 42),
            CancellationToken.None);

        Assert.Equal(42, repository.LastFilter?.IdProducto);
    }

    private static InventoryAlertSnapshot Snapshot()
        => new(
            [
                new StockAlertItem(1, "A", "Producto A", 0m, 5m, 10m, InventoryAlertStatuses.OutOfStock),
                new StockAlertItem(2, "B", "Producto B", 4m, 5m, 10m, InventoryAlertStatuses.LowStock),
                new StockAlertItem(3, "C", "Producto C", 12m, 5m, 10m, InventoryAlertStatuses.OverStock)
            ],
            [
                new ExpirationAlertItem(
                    4,
                    "D",
                    "Producto D",
                    "L1",
                    new DateOnly(2026, 12, 20),
                    15,
                    8m,
                    InventoryAlertStatuses.ExpiringSoon),
                new ExpirationAlertItem(
                    5,
                    "E",
                    "Producto E",
                    "L2",
                    new DateOnly(2026, 11, 30),
                    -5,
                    3m,
                    InventoryAlertStatuses.Expired)
            ]);

    private sealed class FakeInventoryAlertRepository : IInventoryAlertRepository
    {
        public InventoryAlertSnapshot Snapshot { get; set; } = new([], []);
        public int? LastTenantId { get; private set; }
        public int? LastIdTienda { get; private set; }
        public DateTime? LastToday { get; private set; }
        public InventoryAlertFilter? LastFilter { get; private set; }

        public Task<InventoryAlertSnapshot> GetAsync(
            int tenantId,
            int idTienda,
            DateTime today,
            InventoryAlertFilter filter,
            CancellationToken cancellationToken)
        {
            LastTenantId = tenantId;
            LastIdTienda = idTienda;
            LastToday = today;
            LastFilter = filter;
            return Task.FromResult(Snapshot);
        }
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId => 1;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin => true;

        public bool HasPermission(string menuUrl, string action) => true;
        public void Set(int userId, int tenantId, string userName, int idTienda) { }
        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions) { }
        public void Clear() { }
    }

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Utc));

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateOnly(2026, 12, 5));
    }
}
