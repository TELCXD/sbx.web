using System.Data;
using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Inventory;
using Sbx.Application.Services;
using Sbx.Domain.Inventory;

namespace Sbx.UnitTests;

public class ProductSaveHandlerTreeTests
{
    [Fact]
    public async Task CreateAsync_WithTree_CreatesHierarchyAndInitialStock()
    {
        var session = new FakeDbSession();
        var productCommands = new FakeProductCommands();
        var presentations = new FakePresentationRepository();
        var stock = new FakeStockRepository();
        var handler = new ProductSaveHandler(
            session,
            new FakeCurrentUser(),
            new FakeClock(),
            productCommands,
            new NoopProductRepository(),
            presentations,
            new FakeInventoryMovement(),
            stock);

        var request = new ProductWriteRequest(
            "SKU-AC",
            null,
            "Acetaminofén",
            ProductTypes.Individual,
            100m,
            0m,
            0m,
            true,
            null,
            null,
            null,
            null,
            "UNIDAD");

        var drafts = new List<ProductPresentationNodeDraft>
        {
            new("caja", null, null, "Caja", null, 12000m, null, false, false, true, 0),
            new("sobre", "caja", null, "Sobre", 2m, 7000m, null, false, false, false, 1),
            new("pastilla", "sobre", null, "Pastilla", 10m, 800m, null, false, true, false, 2)
        };
        var initialStock = new ProductInitialStockDraft(0, 5m, "L-1", null);

        var id = await handler.CreateAsync(
            request,
            movement: null,
            1,
            CancellationToken.None,
            drafts,
            initialStock);

        Assert.Equal(1, id);
        Assert.Equal(800m, productCommands.LastCreateRequest?.BasePrice);
        Assert.Equal(100m, productCommands.LastCreateRequest?.BaseCost);

        var caja = presentations.SingleByName("Caja");
        var sobre = presentations.SingleByName("Sobre");
        var pastilla = presentations.SingleByName("Pastilla");
        Assert.Equal(20m, caja.FactorBase);
        Assert.Null(caja.IdPresentacionPadre);
        Assert.Equal(10m, sobre.FactorBase);
        Assert.Equal(caja.Id, sobre.IdPresentacionPadre);
        Assert.Equal(2m, sobre.CantidadEnPadre);
        Assert.Equal(1m, pastilla.FactorBase);
        Assert.True(pastilla.EsBase);
        Assert.Equal(sobre.Id, pastilla.IdPresentacionPadre);
        Assert.Equal(10m, pastilla.CantidadEnPadre);
        Assert.Equal(caja.Id, presentations.PrincipalId);

        var receipt = Assert.Single(stock.Receipts);
        var line = Assert.Single(receipt.Lines);
        Assert.Equal(100m, line.Quantity);
        Assert.Equal(100m, line.CantidadBase);
        Assert.Equal(5m, line.CantidadPresentacion);
        Assert.Equal(20m, line.FactorPresentacion);
        Assert.Equal(100m, line.Cost);
        Assert.Equal(caja.Id, line.IdPresentacion);
        Assert.True(session.Committed);
    }

    [Fact]
    public async Task CreateAsync_WeightProduct_ForcesDecimalPresentations()
    {
        var session = new FakeDbSession();
        var productCommands = new FakeProductCommands();
        var presentations = new FakePresentationRepository();
        var handler = new ProductSaveHandler(
            session,
            new FakeCurrentUser(),
            new FakeClock(),
            productCommands,
            new NoopProductRepository(),
            presentations,
            new FakeInventoryMovement(),
            new FakeStockRepository());

        var request = new ProductWriteRequest(
            "SKU-QUESO",
            null,
            "Queso",
            ProductTypes.Individual,
            300m,
            800m,
            0m,
            true,
            null,
            null,
            null,
            null,
            "PESO");

        var drafts = new List<ProductPresentationNodeDraft>
        {
            new("kg", null, null, "Kilogramo", null, 12000m, null, false, true, true, 0)
        };

        await handler.CreateAsync(
            request,
            movement: null,
            1,
            CancellationToken.None,
            drafts);

        Assert.Equal("PESO", productCommands.LastCreateRequest?.SaleType);
        Assert.True(presentations.SingleByName("Kilogramo").PermiteCantidadDecimal);
    }

    [Fact]
    public async Task UpdateAsync_WithTree_UpdatesMovesBaseAndDeactivatesRemoved()
    {
        var session = new FakeDbSession();
        var productCommands = new FakeProductCommands();
        var presentations = new FakePresentationRepository();
        presentations.Seed(
            Presentation(1, 3, "Pastilla", 1m, 800m, isBase: true, quantity: 10m, order: 2),
            Presentation(3, 2, "Sobre", 10m, 7000m, isBase: false, quantity: 2m, order: 1),
            Presentation(2, null, "Caja", 20m, 12000m, isBase: false, quantity: null, order: 0, isPrincipal: true));
        var handler = new ProductSaveHandler(
            session,
            new FakeCurrentUser(),
            new FakeClock(),
            productCommands,
            new NoopProductRepository(),
            presentations,
            new FakeInventoryMovement(),
            new FakeStockRepository());

        var request = new ProductWriteRequest(
            "SKU-AC",
            null,
            "Acetaminofén",
            ProductTypes.Individual,
            100m,
            0m,
            0m,
            true,
            null,
            null,
            null,
            null,
            "UNIDAD");

        var drafts = new List<ProductPresentationNodeDraft>
        {
            new("caja", null, 2, "Caja", null, 12000m, null, false, false, true, 0),
            new("paquete", "caja", null, "Paquete", 4m, 5000m, null, false, false, false, 1),
            new("pastilla", "paquete", 1, "Pastilla", 5m, 800m, null, false, true, false, 2)
        };

        await handler.UpdateAsync(
            1,
            request,
            movement: null,
            1,
            CancellationToken.None,
            drafts);

        Assert.Equal(800m, productCommands.LastUpdateRequest?.BasePrice);
        var caja = presentations.SingleByName("Caja");
        var paquete = presentations.SingleByName("Paquete");
        var pastilla = presentations.SingleByName("Pastilla");
        var sobre = presentations.SingleByName("Sobre");
        Assert.Equal(20m, caja.FactorBase);
        Assert.Equal(caja.Id, paquete.IdPresentacionPadre);
        Assert.Equal(5m, paquete.FactorBase);
        Assert.Equal(4m, paquete.CantidadEnPadre);
        Assert.Equal(paquete.Id, pastilla.IdPresentacionPadre);
        Assert.Equal(1m, pastilla.FactorBase);
        Assert.Equal(5m, pastilla.CantidadEnPadre);
        Assert.False(sobre.Activo);
        Assert.Equal(caja.Id, presentations.PrincipalId);
        Assert.True(session.Committed);
    }

    [Fact]
    public async Task UpdateAsync_AddParentAboveExistingBase_KeepsBaseIdAndSetsNewPrincipal()
    {
        var session = new FakeDbSession();
        var productCommands = new FakeProductCommands();
        var presentations = new FakePresentationRepository();
        presentations.Seed(
            Presentation(1, null, "Unidad", 1m, 800m, isBase: true, quantity: null, order: 0, isPrincipal: true));
        var handler = new ProductSaveHandler(
            session,
            new FakeCurrentUser(),
            new FakeClock(),
            productCommands,
            new NoopProductRepository(),
            presentations,
            new FakeInventoryMovement(),
            new FakeStockRepository());

        var request = new ProductWriteRequest(
            "1934",
            null,
            "Producto 1934",
            ProductTypes.Individual,
            100m,
            0m,
            0m,
            true,
            null,
            null,
            null,
            null,
            "UNIDAD");

        var drafts = new List<ProductPresentationNodeDraft>
        {
            new("caja", null, null, "Caja", null, 12000m, null, false, false, true, 0),
            new("unidad", "caja", 1, "Unidad", 12m, 800m, null, false, true, false, 1)
        };

        await handler.UpdateAsync(
            1,
            request,
            movement: null,
            1,
            CancellationToken.None,
            drafts);

        Assert.Equal(800m, productCommands.LastUpdateRequest?.BasePrice);
        var caja = presentations.SingleByName("Caja");
        var unidad = presentations.SingleByName("Unidad");
        Assert.Equal(1, unidad.Id);
        Assert.True(unidad.EsBase);
        Assert.Equal(caja.Id, unidad.IdPresentacionPadre);
        Assert.Equal(12m, unidad.CantidadEnPadre);
        Assert.Equal(1m, unidad.FactorBase);
        Assert.False(unidad.EsPrincipal);
        Assert.Null(caja.IdPresentacionPadre);
        Assert.Equal(12m, caja.FactorBase);
        Assert.Equal(12000m, caja.PrecioVenta);
        Assert.True(caja.EsPrincipal);
        Assert.Equal(caja.Id, presentations.PrincipalId);
        Assert.True(session.Committed);
    }

    private static ProductPresentationDto Presentation(
        int id,
        int? parentId,
        string name,
        decimal factor,
        decimal price,
        bool isBase,
        decimal? quantity,
        int order,
        bool isPrincipal = false)
        => new(
            id,
            1,
            parentId,
            null,
            name,
            factor,
            price,
            null,
            false,
            isBase,
            true,
            order,
            quantity,
            null,
            null,
            null,
            null,
            isPrincipal);

    private sealed class FakeDbSession : IDbSession
    {
        public IDbConnection Connection => throw new NotSupportedException();
        public IDbTransaction? Transaction { get; private set; }
        public bool HasActiveTransaction => Transaction is not null;
        public int? TenantId => 1;
        public int? IdTienda => 1;
        public bool Committed { get; private set; }

        public Task OpenAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task BeginTransactionAsync(CancellationToken cancellationToken)
        {
            Transaction = new FakeTransaction();
            return Task.CompletedTask;
        }

        public Task CommitAsync(CancellationToken cancellationToken)
        {
            Transaction = null;
            Committed = true;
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
            public void Commit()
            {
            }

            public void Rollback()
            {
            }

            public void Dispose()
            {
            }
        }
    }

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateTime(2026, 12, 3, 12, 0, 0, DateTimeKind.Utc));

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateOnly(2026, 12, 3));
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId => 1;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin => true;

        public bool HasPermission(string menuUrl, string action) => true;

        public void Set(int userId, int tenantId, string userName, int idTienda)
        {
        }

        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions)
        {
        }

        public void Clear()
        {
        }
    }

    private sealed class FakeProductCommands : IProductCommands
    {
        public CreateProductRequest? LastCreateRequest { get; private set; }
        public UpdateProductRequest? LastUpdateRequest { get; private set; }

        public Task<int> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken)
        {
            LastCreateRequest = request;
            return Task.FromResult(1);
        }

        public Task UpdateAsync(int id, UpdateProductRequest request, CancellationToken cancellationToken)
        {
            LastUpdateRequest = request;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(int id, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task RestoreAsync(int id, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakePresentationRepository : IProductPresentationRepository
    {
        public Task<IReadOnlyList<ProductPresentationDto>> GetByBarcodeAsync(
            int tenantId,
            string barcode,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProductPresentationDto>>([]);

        private readonly Dictionary<int, ProductPresentationDto> _store = [];
        private int _nextId = 1;

        public int? PrincipalId { get; private set; }

        public void Seed(params ProductPresentationDto[] presentations)
        {
            foreach (var presentation in presentations)
            {
                _store[presentation.Id] = presentation;
                _nextId = Math.Max(_nextId, presentation.Id + 1);
            }
        }

        public ProductPresentationDto SingleByName(string name)
            => _store.Values.Single(presentation => presentation.Nombre == name);

        public Task<IReadOnlyList<ProductPresentationDto>> GetByProductAsync(
            int tenantId,
            int idProducto,
            bool includeInactive,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProductPresentationDto>>(
                _store.Values.Where(presentation => presentation.IdProducto == idProducto).ToList());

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
            => Task.FromResult(_store.TryGetValue(idPresentacion, out var presentation)
                ? presentation
                : null);

        public Task<int> CreateAsync(
            int tenantId,
            ProductPresentationWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var id = _nextId++;
            _store[id] = ToDto(id, request, isBase: false);
            return Task.FromResult(id);
        }

        public Task<bool> UpdateAsync(
            int tenantId,
            int idPresentacion,
            ProductPresentationWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            if (!_store.TryGetValue(idPresentacion, out var existing))
            {
                return Task.FromResult(false);
            }

            _store[idPresentacion] = ToDto(idPresentacion, request, existing.EsBase);
            return Task.FromResult(true);
        }

        public Task EnsureBaseAsync(
            int tenantId,
            int idProducto,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            if (!_store.Values.Any(presentation => presentation.EsBase))
            {
                var id = _nextId++;
                _store[id] = new ProductPresentationDto(
                    id,
                    idProducto,
                    null,
                    null,
                    "Unidad",
                    1m,
                    0m,
                    null,
                    false,
                    true,
                    true,
                    0,
                    null,
                    null,
                    null,
                    null,
                    null,
                    false);
            }

            return Task.CompletedTask;
        }

        public Task<ProductPresentationDto?> GetBaseAsync(
            int tenantId,
            int idProducto,
            CancellationToken cancellationToken)
            => Task.FromResult(_store.Values.FirstOrDefault(presentation => presentation.EsBase));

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
        {
            foreach (var entry in _store.Where(entry => entry.Value.EsPrincipal
                         && (idPresentacion is null || entry.Key != idPresentacion)).ToList())
            {
                _store[entry.Key] = entry.Value with { EsPrincipal = false };
            }

            return Task.CompletedTask;
        }

        public Task SetPrincipalAsync(
            int tenantId,
            int idPresentacion,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            PrincipalId = idPresentacion;
            if (_store.TryGetValue(idPresentacion, out var presentation))
            {
                _store[idPresentacion] = presentation with { EsPrincipal = true };
            }

            return Task.CompletedTask;
        }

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

        private static ProductPresentationDto ToDto(
            int id,
            ProductPresentationWriteRequest request,
            bool isBase)
            => new(
                id,
                request.IdProducto,
                request.IdPresentacionPadre,
                null,
                request.Nombre,
                request.FactorBase,
                request.PrecioVenta,
                request.CodigoBarras,
                request.PermiteCantidadDecimal,
                isBase,
                request.Activo,
                request.Orden,
                request.CantidadEnPadre,
                request.CodigoInterno,
                request.PrecioPromocional,
                request.PromocionInicio,
                request.PromocionFin,
                request.EsPrincipal);
    }

    private sealed class FakeInventoryMovement : IInventoryMovementUseCase
    {
        public Task ExecuteAsync(StockMovementRequest request, CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task ExecuteInTransactionAsync(StockMovementRequest request, CancellationToken cancellationToken)
            => Task.CompletedTask;
    }

    private sealed class FakeStockRepository : IStockRepository
    {
        public List<StockReceiptHeader> Receipts { get; } = [];

        public Task<IReadOnlyList<StockLot>> GetLotsAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken,
            bool includeNonPositive = false)
            => throw new NotSupportedException();

        public Task<decimal> GetStockAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyDictionary<int, decimal>> GetStockByProductIdsAsync(
            int idTienda,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> GetEntryTypeIdAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(1);

        public Task<int> GetExitTypeIdAsync(string name, CancellationToken cancellationToken)
            => Task.FromResult(2);

        public Task<IReadOnlyList<InventoryMovementTypeOption>> GetMovementTypesAsync(
            StockMovementType tipo,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task CreateReceiptAsync(StockReceiptHeader header, CancellationToken cancellationToken)
        {
            Receipts.Add(header);
            return Task.CompletedTask;
        }

        public Task CreateOutputAsync(StockOutputHeader header, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task CreateSaleOutputAsync(SaleOutputHeader header, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<InventoryMovementListItem>> GetMovementsAsync(
            int idTienda,
            int? idUser,
            StockMovementType? tipo,
            string? term,
            DateTime? from,
            DateTime? to,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }
}
