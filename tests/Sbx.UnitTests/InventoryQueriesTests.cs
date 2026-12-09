using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Application.Services;
using Sbx.Domain.Inventory;

namespace Sbx.UnitTests;

public class InventoryQueriesTests
{
    [Fact]
    public async Task GetMovementsAsync_UsesCurrentStoreAndClampsTake()
    {
        var repository = new FakeStockRepository();
        var queries = new InventoryQueries(repository, new FakeCurrentUser());

        await queries.GetMovementsAsync(
            7,
            StockMovementType.Entrada,
            "LOTE",
            null,
            null,
            5000,
            CancellationToken.None);

        Assert.Equal(7, repository.LastIdTienda);
        Assert.Null(repository.LastIdUser);
        Assert.Equal(StockMovementType.Entrada, repository.LastTipo);
        Assert.Equal("LOTE", repository.LastTerm);
        Assert.Equal(500, repository.LastTake);
    }

    [Fact]
    public async Task GetMovementsAsync_NonAdminFiltersByCurrentUser()
    {
        var repository = new FakeStockRepository();
        var queries = new InventoryQueries(repository, new FakeCurrentUser(isAdmin: false));

        await queries.GetMovementsAsync(7, null, null, null, null, 10, CancellationToken.None);

        Assert.Equal(2, repository.LastIdUser);
    }

    [Fact]
    public async Task GetMovementsAsync_RejectsStoreDifferentFromCurrentUser()
    {
        var queries = new InventoryQueries(new FakeStockRepository(), new FakeCurrentUser());

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            queries.GetMovementsAsync(8, null, null, null, null, 10, CancellationToken.None));
    }

    [Fact]
    public async Task GetMovementsAsync_FiltersByProduct()
    {
        var repository = new FakeStockRepository
        {
            Movements =
            [
                new InventoryMovementListItem(
                    StockMovementType.Entrada,
                    1,
                    DateTime.UtcNow,
                    10,
                    "Producto A",
                    null,
                    null,
                    1m,
                    0m,
                    null,
                    null,
                    null,
                    "admin"),
                new InventoryMovementListItem(
                    StockMovementType.Entrada,
                    2,
                    DateTime.UtcNow,
                    20,
                    "Producto B",
                    null,
                    null,
                    1m,
                    0m,
                    null,
                    null,
                    null,
                    "admin")
            ]
        };
        var queries = new InventoryQueries(repository, new FakeCurrentUser());

        var result = await queries.GetMovementsAsync(
            7,
            null,
            null,
            null,
            null,
            10,
            CancellationToken.None,
            idProducto: 20);

        var movement = Assert.Single(result);
        Assert.Equal(20, movement.IdProducto);
    }

    private sealed class FakeStockRepository : IStockRepository
    {
        public int? LastIdTienda { get; private set; }
        public int? LastIdUser { get; private set; }
        public StockMovementType? LastTipo { get; private set; }
        public string? LastTerm { get; private set; }
        public int LastTake { get; private set; }
        public IReadOnlyList<InventoryMovementListItem> Movements { get; set; } = [];

        public Task<IReadOnlyList<StockLot>> GetLotsAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken,
            bool includeNonPositive = false)
            => Task.FromResult<IReadOnlyList<StockLot>>([]);

        public Task<decimal> GetStockAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken)
            => Task.FromResult(0m);

        public Task<IReadOnlyDictionary<int, decimal>> GetStockByProductIdsAsync(
            int idTienda,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<int, decimal>>(new Dictionary<int, decimal>());

        public Task<int> GetEntryTypeIdAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(1);

        public Task<int> GetExitTypeIdAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(2);

        public Task<IReadOnlyList<InventoryMovementTypeOption>> GetMovementTypesAsync(
            StockMovementType tipo,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<InventoryMovementTypeOption>>([]);

        public Task CreateReceiptAsync(StockReceiptHeader header, CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task CreateOutputAsync(StockOutputHeader header, CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task CreateSaleOutputAsync(SaleOutputHeader header, CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task<IReadOnlyList<InventoryMovementListItem>> GetMovementsAsync(
            int idTienda,
            int? idUser,
            StockMovementType? tipo,
            string? term,
            DateTime? from,
            DateTime? to,
            int take,
            CancellationToken cancellationToken)
        {
            LastIdTienda = idTienda;
            LastIdUser = idUser;
            LastTipo = tipo;
            LastTerm = term;
            LastTake = take;
            return Task.FromResult(Movements);
        }
    }

    private sealed class FakeCurrentUser(bool isAdmin = true) : ICurrentUser
    {
        public int? UserId => 2;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 7;
        public bool IsAdmin => isAdmin;

        public bool HasPermission(string menuUrl, string action) => isAdmin;

        public void Set(int userId, int tenantId, string userName, int idTienda) => throw new NotSupportedException();
        public void SetAuthorization(bool admin, IEnumerable<string> permissions) => throw new NotSupportedException();
        public void Clear() => throw new NotSupportedException();
    }
}
