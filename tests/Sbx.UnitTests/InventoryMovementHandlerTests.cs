using System.Data;
using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Inventory;
using Sbx.Application.Services;
using Sbx.Domain.Inventory;

namespace Sbx.UnitTests;

public class InventoryMovementHandlerTests
{
    [Fact]
    public async Task ExecuteAsync_Entry_UsesSelectedLotAndExpiration()
    {
        var stockRepository = new FakeStockRepository([]);
        var handler = CreateHandler(stockRepository);
        var expiration = new DateOnly(2026, 12, 31);

        await handler.ExecuteAsync(
            new StockMovementRequest(
                1,
                1,
                StockMovementType.Entrada,
                5m,
                10m,
                null,
                Lot: "L-001",
                Expiration: expiration),
            CancellationToken.None);

        var line = Assert.Single(stockRepository.LastReceipt!.Lines);
        Assert.Equal("L-001", line.Lot);
        Assert.Equal(expiration, line.Expiration);
        Assert.Equal(5m, line.Quantity);
    }

    [Fact]
    public async Task ExecuteAsync_Exit_UsesOnlySelectedLot()
    {
        var lot1 = new StockLot("L-001", new DateOnly(2026, 12, 10), 10m, 5m);
        var lot2 = new StockLot("L-002", new DateOnly(2026, 12, 20), 10m, 5m);
        var stockRepository = new FakeStockRepository([lot1, lot2]);
        var handler = CreateHandler(stockRepository);

        await handler.ExecuteAsync(
            new StockMovementRequest(
                1,
                1,
                StockMovementType.Salida,
                5m,
                0m,
                null,
                Lot: "L-002",
                Expiration: lot2.Expiration),
            CancellationToken.None);

        var allocation = Assert.Single(stockRepository.LastOutput!.Allocations);
        Assert.Equal("L-002", allocation.Lot);
        Assert.Equal(5m, allocation.Quantity);
    }

    [Fact]
    public async Task ExecuteAsync_ExitWithoutLot_UsesFefo()
    {
        var lot1 = new StockLot("L-001", new DateOnly(2026, 12, 10), 10m, 5m);
        var lot2 = new StockLot("L-002", new DateOnly(2026, 12, 20), 10m, 5m);
        var stockRepository = new FakeStockRepository([lot2, lot1]);
        var handler = CreateHandler(stockRepository);

        await handler.ExecuteAsync(
            new StockMovementRequest(
                1,
                1,
                StockMovementType.Salida,
                15m,
                0m,
                null),
            CancellationToken.None);

        Assert.Collection(
            stockRepository.LastOutput!.Allocations,
            first =>
            {
                Assert.Equal("L-001", first.Lot);
                Assert.Equal(10m, first.Quantity);
            },
            second =>
            {
                Assert.Equal("L-002", second.Lot);
                Assert.Equal(5m, second.Quantity);
            });
    }

    [Fact]
    public async Task ExecuteAsync_Exit_WithInsufficientLotStock_Throws()
    {
        var lot = new StockLot("L-001", new DateOnly(2026, 12, 10), 5m, 5m);
        var handler = CreateHandler(new FakeStockRepository([lot]));

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                new StockMovementRequest(
                    1,
                    1,
                    StockMovementType.Salida,
                    10m,
                    0m,
                    null,
                    Lot: "L-001",
                    Expiration: lot.Expiration),
                CancellationToken.None));
    }

    private static InventoryMovementHandler CreateHandler(FakeStockRepository stockRepository)
        => new(
            new FakeDbSession(),
            new FakeCurrentUser(),
            stockRepository,
            new FakeProductPresentationRepository());

    private sealed class FakeDbSession : IDbSession
    {
        public IDbConnection Connection => throw new NotSupportedException();
        public IDbTransaction? Transaction { get; private set; }
        public bool HasActiveTransaction => Transaction is not null;
        public int? TenantId => 1;
        public int? IdTienda => 1;

        public Task OpenAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task BeginTransactionAsync(CancellationToken cancellationToken)
        {
            Transaction = new FakeTransaction();
            return Task.CompletedTask;
        }

        public Task CommitAsync(CancellationToken cancellationToken)
        {
            Transaction = null;
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken cancellationToken)
        {
            Transaction = null;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;

        private sealed class FakeTransaction : IDbTransaction
        {
            public IDbConnection? Connection => null;
            public IsolationLevel IsolationLevel => IsolationLevel.ReadCommitted;
            public void Commit() { }
            public void Rollback() { }
            public void Dispose() { }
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

    private sealed class FakeStockRepository(IReadOnlyList<StockLot> lots) : IStockRepository
    {
        public StockReceiptHeader? LastReceipt { get; private set; }
        public StockOutputHeader? LastOutput { get; private set; }

        public Task<IReadOnlyList<StockLot>> GetLotsAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken,
            bool includeNonPositive = false)
            => Task.FromResult(lots);

        public Task<decimal> GetStockAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken)
            => Task.FromResult(0m);

        public Task<IReadOnlyDictionary<int, decimal>> GetStockByProductIdsAsync(
            int idTienda,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<int, decimal>>(
                new Dictionary<int, decimal>());

        public Task<int> GetEntryTypeIdAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(1);

        public Task<int> GetExitTypeIdAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(2);

        public Task<IReadOnlyList<InventoryMovementTypeOption>> GetMovementTypesAsync(
            StockMovementType tipo,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<InventoryMovementTypeOption>>([]);

        public Task CreateReceiptAsync(StockReceiptHeader header, CancellationToken cancellationToken)
        {
            LastReceipt = header;
            return Task.CompletedTask;
        }

        public Task CreateOutputAsync(StockOutputHeader header, CancellationToken cancellationToken)
        {
            LastOutput = header;
            return Task.CompletedTask;
        }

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
            => Task.FromResult<IReadOnlyList<InventoryMovementListItem>>([]);
    }

    private sealed class FakeProductPresentationRepository : IProductPresentationRepository
    {
        public Task<IReadOnlyList<ProductPresentationDto>> GetByProductAsync(
            int tenantId,
            int idProducto,
            bool includeInactive,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProductPresentationDto>>([]);

        public Task<IReadOnlyDictionary<int, ProductPresentationDto>> GetPrincipalByProductIdsAsync(
            int tenantId,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<int, ProductPresentationDto>>(
                new Dictionary<int, ProductPresentationDto>());

        public Task<ProductPresentationDto?> GetByIdAsync(
            int tenantId,
            int idPresentacion,
            CancellationToken cancellationToken)
            => Task.FromResult<ProductPresentationDto?>(null);

        public Task<IReadOnlyList<ProductPresentationDto>> GetByBarcodeAsync(
            int tenantId,
            string barcode,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProductPresentationDto>>([]);

        public Task<int> CreateAsync(
            int tenantId,
            ProductPresentationWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> UpdateAsync(
            int tenantId,
            int idPresentacion,
            ProductPresentationWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task EnsureBaseAsync(
            int tenantId,
            int idProducto,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task<ProductPresentationDto?> GetBaseAsync(
            int tenantId,
            int idProducto,
            CancellationToken cancellationToken)
            => Task.FromResult<ProductPresentationDto?>(null);

        public Task UpdateBaseAsync(
            int tenantId,
            int idProducto,
            string nombre,
            decimal precioVenta,
            string? codigoBarras,
            bool permiteCantidadDecimal,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task<bool> UpdatePriceAsync(
            int tenantId,
            int idPresentacion,
            decimal precioVenta,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task UpdateBaseMetadataAsync(
            int tenantId,
            int idProducto,
            string? codigoInterno,
            decimal? precioPromocional,
            DateTime? promocionInicio,
            DateTime? promocionFin,
            bool esPrincipal,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task ClearPrincipalExceptAsync(
            int tenantId,
            int idProducto,
            int? idPresentacion,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task SetPrincipalAsync(
            int tenantId,
            int idPresentacion,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task EnsurePrincipalAsync(
            int tenantId,
            int idProducto,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task DeactivateNonBaseAsync(
            int tenantId,
            int idProducto,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;
    }
}
