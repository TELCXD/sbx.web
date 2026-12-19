using System.Data;
using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Inventory;
using Sbx.Domain.Catalog;
using Sbx.Domain.Inventory;

namespace Sbx.UnitTests;

public class PackageAssemblyHandlerTests
{
    [Fact]
    public async Task ExecuteAsync_AssemblesPackageAndDeductsComponents()
    {
        var package = new Product
        {
            Id = 10,
            TenantId = 1,
            Name = "Ancheta",
            TipoProducto = ProductTypes.Paquete,
            IsInventoryTracked = true,
            SaleType = "UNIDAD",
            BasePrice = 1000m
        };
        var wine = new Product
        {
            Id = 1,
            TenantId = 1,
            Name = "Vino",
            TipoProducto = ProductTypes.Individual,
            IsInventoryTracked = true,
            BaseCost = 100m
        };
        var cheese = new Product
        {
            Id = 2,
            TenantId = 1,
            Name = "Queso",
            TipoProducto = ProductTypes.Individual,
            IsInventoryTracked = true,
            BaseCost = 200m
        };

        var products = new FakeProductRepository([package, wine, cheese]);
        var packages = new FakeProductPackageRepository(new Dictionary<int, IReadOnlyList<ProductPackageComponentDto>>
        {
            [10] =
            [
                new ProductPackageComponentDto(
                    1, 10, 1, "Vino", null, null, null, 1m, 2m, 2m, 0),
                new ProductPackageComponentDto(
                    2, 10, 2, "Queso", null, null, null, 1m, 3m, 3m, 1)
            ]
        });
        var assemblyRepository = new FakePackageAssemblyRepository();
        var stockRepository = new FakeStockRepository(new Dictionary<int, IReadOnlyList<StockLot>>
        {
            [1] = [new StockLot("L1", new DateOnly(2027, 1, 1), 10m, 100m)],
            [2] = [new StockLot("L2", new DateOnly(2027, 2, 1), 10m, 200m)]
        });
        var session = new FakeSession();
        var handler = new AssemblePackageHandler(
            session,
            new FakeClock(),
            new FakeCurrentUser(),
            products,
            packages,
            assemblyRepository,
            stockRepository,
            new FakePresentationRepository());

        var result = await handler.ExecuteAsync(
            new PackageAssemblyRequest(1, 10, 2m, null, "Armado de prueba"),
            CancellationToken.None);

        Assert.Equal(1, result.IdArmado);
        Assert.Equal("ARM-000001", result.Numero);
        Assert.Equal(2m, result.Cantidad);
        Assert.Equal(1600m, result.CostoTotal);
        Assert.Equal(800m, result.CostoUnitario);
        Assert.True(session.Committed);

        Assert.NotNull(assemblyRepository.Header);
        Assert.Equal(2m, assemblyRepository.Header!.Cantidad);
        Assert.Equal(2, assemblyRepository.Details.Count);
        Assert.Contains(assemblyRepository.Details, detail =>
            detail.IdProducto == 1 && detail.CantidadBase == 4m && detail.CantidadPorPaquete == 2m);
        Assert.Contains(assemblyRepository.Details, detail =>
            detail.IdProducto == 2 && detail.CantidadBase == 6m && detail.CantidadPorPaquete == 3m);

        Assert.Equal(2, stockRepository.Outputs.Count);
        Assert.Contains(stockRepository.Outputs, output =>
            output.IdProducto == 1 && output.Allocations.Single().Quantity == 4m);
        Assert.Contains(stockRepository.Outputs, output =>
            output.IdProducto == 2 && output.Allocations.Single().Quantity == 6m);

        var receipt = Assert.Single(stockRepository.Receipts);
        var line = Assert.Single(receipt.Lines);
        Assert.Equal(10, line.IdProducto);
        Assert.Equal("ARM-000001", line.Lot);
        Assert.Equal(2m, line.Quantity);
        Assert.Equal(800m, line.Cost);
    }

    [Fact]
    public async Task ExecuteAsync_WithInsufficientComponentStock_ThrowsAndDoesNotAssemble()
    {
        var package = new Product
        {
            Id = 10,
            TenantId = 1,
            Name = "Ancheta",
            TipoProducto = ProductTypes.Paquete,
            IsInventoryTracked = true,
            SaleType = "UNIDAD"
        };
        var wine = new Product
        {
            Id = 1,
            TenantId = 1,
            Name = "Vino",
            TipoProducto = ProductTypes.Individual,
            IsInventoryTracked = true,
            BaseCost = 100m
        };

        var products = new FakeProductRepository([package, wine]);
        var packages = new FakeProductPackageRepository(new Dictionary<int, IReadOnlyList<ProductPackageComponentDto>>
        {
            [10] =
            [
                new ProductPackageComponentDto(
                    1, 10, 1, "Vino", null, null, null, 1m, 2m, 2m, 0)
            ]
        });
        var assemblyRepository = new FakePackageAssemblyRepository();
        var stockRepository = new FakeStockRepository(new Dictionary<int, IReadOnlyList<StockLot>>
        {
            [1] = [new StockLot("L1", new DateOnly(2027, 1, 1), 1m, 100m)]
        });
        var handler = new AssemblePackageHandler(
            new FakeSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            products,
            packages,
            assemblyRepository,
            stockRepository,
            new FakePresentationRepository());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                new PackageAssemblyRequest(1, 10, 2m, null, null),
                CancellationToken.None));

        Assert.Contains("Vino", exception.Message);
        Assert.Null(assemblyRepository.Header);
        Assert.Empty(stockRepository.Outputs);
        Assert.Empty(stockRepository.Receipts);
    }

    [Fact]
    public async Task AnnulAsync_WithSales_Throws()
    {
        var assemblyRepository = new FakePackageAssemblyRepository
        {
            Assembly = CreateAssembly(),
            HasSales = true
        };
        var stockRepository = new FakeStockRepository(new Dictionary<int, IReadOnlyList<StockLot>>
        {
            [10] = [new StockLot("ARM-000001", new DateOnly(2099, 12, 31), 2m, 800m)]
        });
        var handler = new AssemblePackageHandler(
            new FakeSession(),
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository([]),
            new FakeProductPackageRepository(
                new Dictionary<int, IReadOnlyList<ProductPackageComponentDto>>()),
            assemblyRepository,
            stockRepository,
            new FakePresentationRepository());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.AnnulAsync(1, 1, CancellationToken.None));

        Assert.Contains("ventas", exception.Message);
        Assert.False(assemblyRepository.MarkedAnnulled);
    }

    [Fact]
    public async Task AnnulAsync_RestoresComponentsAndRemovesPackageStock()
    {
        var assemblyRepository = new FakePackageAssemblyRepository
        {
            Assembly = CreateAssembly()
        };
        var stockRepository = new FakeStockRepository(new Dictionary<int, IReadOnlyList<StockLot>>
        {
            [10] = [new StockLot("ARM-000001", new DateOnly(2099, 12, 31), 2m, 800m)]
        });
        var session = new FakeSession();
        var handler = new AssemblePackageHandler(
            session,
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeProductRepository([]),
            new FakeProductPackageRepository(
                new Dictionary<int, IReadOnlyList<ProductPackageComponentDto>>()),
            assemblyRepository,
            stockRepository,
            new FakePresentationRepository());

        await handler.AnnulAsync(1, 1, CancellationToken.None);

        Assert.True(session.Committed);
        Assert.True(assemblyRepository.MarkedAnnulled);
        var receipt = Assert.Single(stockRepository.Receipts);
        Assert.Equal(2, receipt.Lines.Count);
        Assert.Contains(receipt.Lines, line => line.IdProducto == 1 && line.Quantity == 4m);
        Assert.Contains(receipt.Lines, line => line.IdProducto == 2 && line.Quantity == 6m);
        var output = Assert.Single(stockRepository.Outputs);
        Assert.Equal(10, output.IdProducto);
        Assert.Equal(2m, output.Allocations.Single().Quantity);
    }

    private static PackageAssemblyDto CreateAssembly()
        => new(
            1,
            10,
            "ARM-000001",
            "ARM-000001",
            null,
            2m,
            1600m,
            800m,
            "REGISTRADO",
            [
                new PackageAssemblyComponentDto(
                    1, null, null, 1m, 4m, 2m, 100m, "L1", new DateOnly(2027, 1, 1)),
                new PackageAssemblyComponentDto(
                    2, null, null, 1m, 6m, 3m, 200m, "L2", new DateOnly(2027, 2, 1))
            ]);

    private sealed class FakeProductRepository(IReadOnlyList<Product> products) : IProductRepository
    {
        public Task<IReadOnlyList<Product>> GetByIdsAsync(
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Product>>(
                products.Where(product => ids.Contains(product.Id)).ToList());

        public Task<IReadOnlyList<Product>> SearchAsync(
            string? term,
            int take,
            CancellationToken cancellationToken,
            bool includeInactive = false,
            ProductSearchMode searchMode = ProductSearchMode.Default)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<Product>> GetTopSellingAsync(
            int idTienda,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<Product?> GetByBarcodeAsync(
            string barcode,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CreateAsync(
            ProductWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> UpdateAsync(
            int id,
            ProductWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> SoftDeleteAsync(
            int id,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> RestoreAsync(
            int id,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<PricingData> GetPricingDataAsync(
            int idProducto,
            int? idCliente,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ProductFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeProductPackageRepository(
        IReadOnlyDictionary<int, IReadOnlyList<ProductPackageComponentDto>> components)
        : IProductPackageRepository
    {
        public Task<IReadOnlyList<ProductPackageComponentDto>> GetComponentsAsync(
            int tenantId,
            int idProductoPaquete,
            CancellationToken cancellationToken)
            => Task.FromResult(
                components.TryGetValue(idProductoPaquete, out var items)
                    ? items
                    : (IReadOnlyList<ProductPackageComponentDto>)[]);

        public Task<IReadOnlyDictionary<int, IReadOnlyList<ProductPackageComponentDto>>> GetComponentsByPackageIdsAsync(
            int tenantId,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task ReplaceComponentsAsync(
            int tenantId,
            int idProductoPaquete,
            IReadOnlyList<ProductPackageComponentRequest> componentRequests,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task DeleteComponentsAsync(
            int tenantId,
            int idProductoPaquete,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakePackageAssemblyRepository : IPackageAssemblyRepository
    {
        public AssemblyHeader? Header { get; private set; }
        public List<AssemblyDetail> Details { get; } = [];
        public PackageAssemblyDto? Assembly { get; init; }
        public bool HasSales { get; init; }
        public bool MarkedAnnulled { get; private set; }

        public Task<int> CreateHeaderAsync(
            int tenantId,
            int idTienda,
            int idProductoPaquete,
            decimal cantidad,
            DateOnly? expiration,
            decimal costoTotal,
            decimal costoUnitario,
            string? comentario,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            Header = new AssemblyHeader(
                idProductoPaquete,
                cantidad,
                costoTotal,
                costoUnitario);
            return Task.FromResult(1);
        }

        public Task UpdateNumberAsync(
            int tenantId,
            int idArmado,
            string numero,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.CompletedTask;

        public Task CreateDetailAsync(
            int tenantId,
            int idArmado,
            int idProducto,
            int? idPresentacion,
            string? presentationName,
            decimal factorPresentacion,
            decimal cantidadBase,
            decimal cantidadPresentacion,
            decimal cantidadPorPaquete,
            decimal costoUnitario,
            string lot,
            DateOnly expiration,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            Details.Add(new AssemblyDetail(
                idProducto,
                cantidadBase,
                cantidadPorPaquete,
                lot));
            return Task.CompletedTask;
        }

        public Task<PackageAssemblyDto?> GetByLotAsync(
            int tenantId,
            int idTienda,
            int idProducto,
            string lot,
            CancellationToken cancellationToken)
            => Task.FromResult(Assembly);

        public Task<PackageAssemblyDto?> GetByIdAsync(
            int tenantId,
            int idTienda,
            int idArmado,
            CancellationToken cancellationToken)
            => Task.FromResult(Assembly);

        public Task<IReadOnlyList<PackageAssemblyListItem>> ListAsync(
            int tenantId,
            int idTienda,
            string? term,
            bool includeAnnulled,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> HasSalesForLotAsync(
            int tenantId,
            int idTienda,
            int idProducto,
            string lot,
            CancellationToken cancellationToken)
            => Task.FromResult(HasSales);

        public Task MarkAnnulledAsync(
            int tenantId,
            int idArmado,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            MarkedAnnulled = true;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeStockRepository(
        IReadOnlyDictionary<int, IReadOnlyList<StockLot>> lots) : IStockRepository
    {
        public List<StockOutputHeader> Outputs { get; } = [];
        public List<StockReceiptHeader> Receipts { get; } = [];

        public Task<IReadOnlyList<StockLot>> GetLotsAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken,
            bool includeNonPositive = false)
            => Task.FromResult(
                lots.TryGetValue(idProducto, out var items)
                    ? items
                    : (IReadOnlyList<StockLot>)[]);

        public Task<decimal> GetStockAsync(
            int idTienda,
            int idProducto,
            CancellationToken cancellationToken)
            => Task.FromResult(0m);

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

        public Task CreateReceiptAsync(
            StockReceiptHeader header,
            CancellationToken cancellationToken)
        {
            Receipts.Add(header);
            return Task.CompletedTask;
        }

        public Task CreateOutputAsync(
            StockOutputHeader header,
            CancellationToken cancellationToken)
        {
            Outputs.Add(header);
            return Task.CompletedTask;
        }

        public Task CreateSaleOutputAsync(
            SaleOutputHeader header,
            CancellationToken cancellationToken)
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

    private sealed class FakePresentationRepository : IProductPresentationRepository
    {
        public Task<IReadOnlyList<ProductPresentationDto>> GetByProductAsync(
            int tenantId,
            int idProducto,
            bool includeInactive,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProductPresentationDto>>(
            [
                new ProductPresentationDto(
                    1,
                    idProducto,
                    null,
                    null,
                    "Paquete",
                    1m,
                    1000m,
                    null,
                    false,
                    true,
                    true,
                    0)
            ]);

        public Task<ProductPresentationDto?> GetByIdAsync(
            int tenantId,
            int idPresentacion,
            CancellationToken cancellationToken)
            => Task.FromResult<ProductPresentationDto?>(null);

        public Task<IReadOnlyDictionary<int, ProductPresentationDto>> GetPrincipalByProductIdsAsync(
            int tenantId,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<ProductPresentationDto>> GetByBarcodeAsync(
            int tenantId,
            string barcode,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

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

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId => 2;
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

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc));

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateOnly(2026, 12, 1));
    }

    private sealed class FakeSession : IDbSession
    {
        private bool _active;

        public IDbConnection Connection => throw new NotSupportedException();
        public IDbTransaction? Transaction => null;
        public bool HasActiveTransaction => _active;
        public int? TenantId => 1;
        public int? IdTienda => 1;
        public bool Committed { get; private set; }
        public bool RolledBack { get; private set; }

        public Task OpenAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task BeginTransactionAsync(CancellationToken cancellationToken)
        {
            _active = true;
            return Task.CompletedTask;
        }

        public Task CommitAsync(CancellationToken cancellationToken)
        {
            _active = false;
            Committed = true;
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken cancellationToken)
        {
            _active = false;
            RolledBack = true;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed record AssemblyHeader(
        int IdProductoPaquete,
        decimal Cantidad,
        decimal CostoTotal,
        decimal CostoUnitario);

    private sealed record AssemblyDetail(
        int IdProducto,
        decimal CantidadBase,
        decimal CantidadPorPaquete,
        string Lot);
}
