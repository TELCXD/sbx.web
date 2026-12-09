using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Application.Services;

namespace Sbx.UnitTests;

public class InventoryStockQueriesTests
{
    [Fact]
    public async Task GetStockSummaryAsync_ComputesCategoryAndUnitTotals()
    {
        var repository = new FakeRepository
        {
            Items =
            [
                new InventoryStockSummaryItem(1, "SKU-1", "Producto A", "UNIDAD", false, "Unidad", 10m, "Unidad", 1m),
                new InventoryStockSummaryItem(2, "SKU-2", "Producto B", "UNIDAD", true, "Unidad", 100m, "Caja", 20m),
                new InventoryStockSummaryItem(3, "SKU-3", "Producto C", "PESO", false, "kilogramo", 5m, "kilogramo", 1m)
            ]
        };
        var queries = new InventoryStockQueries(repository, new FakeCurrentUser());

        var result = await queries.GetStockSummaryAsync(7, "  prod  ", 2, CancellationToken.None);

        Assert.Equal(1, repository.LastTenantId);
        Assert.Equal(7, repository.LastIdTienda);
        Assert.Equal("prod", repository.LastTerm);
        Assert.Equal(2, repository.LastIdProducto);
        Assert.Equal(3, result.ProductCount);
        Assert.Equal(
            ["Producto A", "Producto B", "Producto C"],
            result.Items.Select(item => item.ProductName));

        var sinConversion = Assert.Single(
            result.CategoryTotals,
            total => total.Category == StockSummaryCategory.SinConversion);
        Assert.Equal(1, sinConversion.ProductCount);
        Assert.Equal(10m, sinConversion.Total);

        var conConversion = Assert.Single(
            result.CategoryTotals,
            total => total.Category == StockSummaryCategory.ConConversion);
        Assert.Equal(1, conConversion.ProductCount);
        Assert.Equal(100m, conConversion.Total);

        var peso = Assert.Single(
            result.CategoryTotals,
            total => total.Category == StockSummaryCategory.Peso);
        Assert.Equal(1, peso.ProductCount);
        Assert.Equal(5m, peso.Total);

        var unidad = Assert.Single(result.UnitTotals, total => total.UnitName == "Unidad");
        Assert.Equal(110m, unidad.Total);

        var kilogramo = Assert.Single(result.UnitTotals, total => total.UnitName == "kilogramo");
        Assert.Equal(5m, kilogramo.Total);
    }

    [Fact]
    public async Task GetStockSummaryAsync_RejectsDifferentStore()
    {
        var queries = new InventoryStockQueries(new FakeRepository(), new FakeCurrentUser());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            queries.GetStockSummaryAsync(8, null, null, CancellationToken.None));
    }

    private sealed class FakeRepository : IInventoryStockRepository
    {
        public IReadOnlyList<InventoryStockSummaryItem> Items { get; set; } = [];
        public int? LastTenantId { get; private set; }
        public int? LastIdTienda { get; private set; }
        public string? LastTerm { get; private set; }
        public int? LastIdProducto { get; private set; }

        public Task<IReadOnlyList<InventoryStockSummaryItem>> GetStockSummaryAsync(
            int tenantId,
            int idTienda,
            string? term,
            int? idProducto,
            CancellationToken cancellationToken)
        {
            LastTenantId = tenantId;
            LastIdTienda = idTienda;
            LastTerm = term;
            LastIdProducto = idProducto;
            return Task.FromResult(Items);
        }
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId => 2;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 7;
        public bool IsAdmin => true;

        public bool HasPermission(string menuUrl, string action) => true;

        public void Set(int userId, int tenantId, string userName, int idTienda) => throw new NotSupportedException();
        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
    }
}
