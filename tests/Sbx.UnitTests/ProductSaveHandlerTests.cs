using System.Data;
using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Application.Inventory;
using Sbx.Application.Services;
using Sbx.Domain.Catalog;
using Sbx.Domain.Inventory;

namespace Sbx.UnitTests;

public class ProductSaveHandlerTests
{
    [Fact]
    public async Task UpdateAsync_UpdatesPrincipalPresentationPrice()
    {
        var session = new FakeDbSession();
        var productCommands = new FakeProductCommands();
        var presentationRepository = new FakeProductPresentationRepository(
        [
            Presentation(29, "Pañal", 1m, 1200m, isBase: true),
            Presentation(30, "paca", 50m, 45000m, isBase: false, parentId: 29, esPrincipal: true)
        ]);
        var handler = CreateHandler(session, productCommands, presentationRepository);

        await handler.UpdateAsync(
            1,
            ValidRequest(1200m),
            movement: null,
            1,
            CancellationToken.None,
            principalPrice: 50000m);

        Assert.Equal(1200m, productCommands.LastRequest?.BasePrice);
        Assert.Equal(30, presentationRepository.LastUpdatedPresentationId);
        Assert.Equal(50000m, presentationRepository.LastUpdatedPrice);
        Assert.True(session.Committed);
    }

    [Fact]
    public async Task UpdateAsync_UsesExplicitPrincipalInsteadOfHighestFactor()
    {
        var session = new FakeDbSession();
        var productCommands = new FakeProductCommands();
        var presentationRepository = new FakeProductPresentationRepository(
        [
            Presentation(29, "Huevo", 1m, 800m, isBase: true),
            Presentation(30, "Caja", 50m, 45000m, isBase: false, parentId: 29),
            Presentation(31, "Panal", 30m, 12000m, isBase: false, parentId: 29, esPrincipal: true)
        ]);
        var handler = CreateHandler(session, productCommands, presentationRepository);

        await handler.UpdateAsync(
            1,
            ValidRequest(800m),
            movement: null,
            1,
            CancellationToken.None,
            principalPrice: 13000m);

        Assert.Equal(31, presentationRepository.LastUpdatedPresentationId);
        Assert.Equal(13000m, presentationRepository.LastUpdatedPrice);
        Assert.True(session.Committed);
    }

    [Fact]
    public async Task UpdateAsync_WhenPrincipalIsBase_UpdatesProductBasePrice()
    {
        var session = new FakeDbSession();
        var productCommands = new FakeProductCommands();
        var presentationRepository = new FakeProductPresentationRepository(
        [
            Presentation(29, "Pañal", 1m, 1200m, isBase: true, esPrincipal: true)
        ]);
        var handler = CreateHandler(session, productCommands, presentationRepository);

        await handler.UpdateAsync(
            1,
            ValidRequest(1200m),
            movement: null,
            1,
            CancellationToken.None,
            principalPrice: 1500m);

        Assert.Equal(1500m, productCommands.LastRequest?.BasePrice);
        Assert.Null(presentationRepository.LastUpdatedPresentationId);
        Assert.True(session.Committed);
    }

    [Fact]
    public async Task UpdateAsync_WithMovement_AppliesPrincipalPresentation()
    {
        var session = new FakeDbSession();
        var productCommands = new FakeProductCommands();
        var presentationRepository = new FakeProductPresentationRepository(
        [
            Presentation(29, "Huevo", 1m, 800m, isBase: true),
            Presentation(30, "Panal", 30m, 12000m, isBase: false, parentId: 29, esPrincipal: true)
        ]);
        var inventoryMovement = new FakeInventoryMovement();
        var handler = CreateHandler(
            session,
            productCommands,
            presentationRepository,
            inventoryMovement);
        var request = ValidRequest(800m) with { BaseCost = 400m };

        var expiration = new DateOnly(2026, 12, 31);
        await handler.UpdateAsync(
            1,
            request,
            new ProductStockMovement(
                StockMovementType.Entrada,
                5m,
                Lot: "L-001",
                Expiration: expiration),
            1,
            CancellationToken.None);

        Assert.NotNull(inventoryMovement.LastRequest);
        Assert.Equal(30, inventoryMovement.LastRequest!.IdPresentacion!.Value);
        Assert.Equal(5m, inventoryMovement.LastRequest.Cantidad);
        Assert.Equal(12000m, inventoryMovement.LastRequest.CostoUnitario);
        Assert.Equal("L-001", inventoryMovement.LastRequest.Lot);
        Assert.Equal(expiration, inventoryMovement.LastRequest.Expiration);
        Assert.True(session.Committed);
    }

    [Fact]
    public async Task CreateAsync_RejectsBarcodeAlreadyUsedByAnotherProduct()
    {
        var session = new FakeDbSession();
        var productCommands = new FakeProductCommands();
        var handler = new ProductSaveHandler(
            session,
            new FakeCurrentUser(),
            new FakeClock(),
            productCommands,
            new NoopProductRepository("DUP-1"),
            new FakeProductPresentationRepository([]),
            new FakeInventoryMovement(),
            new FakeStockRepository());
        var request = ValidRequest(100m) with { Barcode = "DUP-1" };

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => handler.CreateAsync(request, null, 1, CancellationToken.None));

        Assert.Contains("DUP-1", exception.Message);
        Assert.False(session.Committed);
    }

    [Fact]
    public async Task CreateAsync_RejectsBarcodeAlreadyUsedByAnotherPresentation()
    {
        var session = new FakeDbSession();
        var productCommands = new FakeProductCommands();
        var presentationRepository = new FakeProductPresentationRepository(
        [
            Presentation(29, "Caja", 10m, 12000m, isBase: false, barcode: "DUP-P")
        ]);
        var handler = new ProductSaveHandler(
            session,
            new FakeCurrentUser(),
            new FakeClock(),
            productCommands,
            new NoopProductRepository(),
            presentationRepository,
            new FakeInventoryMovement(),
            new FakeStockRepository());
        var request = ValidRequest(100m) with { Barcode = "DUP-P" };

        var exception = await Assert.ThrowsAsync<ArgumentException>(
            () => handler.CreateAsync(request, null, 1, CancellationToken.None));

        Assert.Contains("DUP-P", exception.Message);
        Assert.False(session.Committed);
    }

    [Fact]
    public async Task CreateAsync_Package_SavesComponentsAndForcesInventory()
    {
        var session = new FakeDbSession();
        var productCommands = new FakeProductCommands();
        var packageRepository = new FakeProductPackageRepository();
        var products = new PackageProductRepository(
        [
            new Product
            {
                Id = 2,
                Name = "Vino",
                TipoProducto = ProductTypes.Individual,
                IsInventoryTracked = true,
                BaseCost = 100m
            },
            new Product
            {
                Id = 3,
                Name = "Queso",
                TipoProducto = ProductTypes.Individual,
                IsInventoryTracked = true,
                BaseCost = 200m
            }
        ]);
        var handler = new ProductSaveHandler(
            session,
            new FakeCurrentUser(),
            new FakeClock(),
            productCommands,
            products,
            new FakeProductPresentationRepository([]),
            new FakeInventoryMovement(),
            new FakeStockRepository(),
            packageRepository);
        var request = new ProductWriteRequest(
            "PKG-1",
            null,
            "Ancheta",
            ProductTypes.Paquete,
            0m,
            1000m,
            0m,
            false,
            null,
            null,
            null,
            null,
            "PESO");

        await handler.CreateAsync(
            request,
            null,
            1,
            CancellationToken.None,
            packageComponents:
            [
                new ProductPackageComponentDraft(2, null, 2m),
                new ProductPackageComponentDraft(3, null, 1m)
            ]);

        Assert.True(session.Committed);
        Assert.NotNull(productCommands.LastCreateRequest);
        Assert.Equal(ProductTypes.Paquete, productCommands.LastCreateRequest!.TipoProducto);
        Assert.Equal(400m, productCommands.LastCreateRequest.BaseCost);
        Assert.True(productCommands.LastCreateRequest.IsInventoryTracked);
        Assert.Equal("UNIDAD", productCommands.LastCreateRequest.SaleType);
        Assert.NotNull(packageRepository.LastComponents);
        Assert.Equal(2, packageRepository.LastComponents!.Count);
        Assert.Equal(2m, packageRepository.LastComponents[0].Cantidad);
        Assert.Equal(2m, packageRepository.LastComponents[0].CantidadBase);
        Assert.Equal(1m, packageRepository.LastComponents[1].Cantidad);
        Assert.Equal(1m, packageRepository.LastComponents[1].CantidadBase);
    }

    private static ProductSaveHandler CreateHandler(
        FakeDbSession session,
        FakeProductCommands productCommands,
        FakeProductPresentationRepository presentationRepository,
        FakeInventoryMovement? inventoryMovement = null)
        => new(
            session,
            new FakeCurrentUser(),
            new FakeClock(),
            productCommands,
            new NoopProductRepository(),
            presentationRepository,
            inventoryMovement ?? new FakeInventoryMovement(),
            new FakeStockRepository());

    private static ProductWriteRequest ValidRequest(decimal basePrice)
        => new(
            "SKU-1",
            null,
            "Winny etp1",
            ProductTypes.Individual,
            10m,
            basePrice,
            0m,
            true,
            null,
            null,
            null,
            null,
            "UNIDAD");

    private static ProductPresentationDto Presentation(
        int id,
        string name,
        decimal factor,
        decimal price,
        bool isBase,
        int? parentId = null,
        bool esPrincipal = false,
        string? barcode = null)
        => new(
            id,
            1,
            parentId,
            null,
            name,
            factor,
            price,
            barcode,
            false,
            isBase,
            true,
            0,
            null,
            null,
            null,
            null,
            null,
            esPrincipal);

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
        public UpdateProductRequest? LastRequest { get; private set; }
        public CreateProductRequest? LastCreateRequest { get; private set; }

        public Task<int> CreateAsync(CreateProductRequest request, CancellationToken cancellationToken)
        {
            LastCreateRequest = request;
            return Task.FromResult(123);
        }

        public Task UpdateAsync(int id, UpdateProductRequest request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.CompletedTask;
        }

        public Task DeleteAsync(int id, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task RestoreAsync(int id, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class PackageProductRepository(IReadOnlyList<Product> products) : IProductRepository
    {
        public Task<IReadOnlyList<Product>> SearchAsync(
            string? term,
            int take,
            CancellationToken cancellationToken,
            bool includeInactive = false,
            ProductSearchMode searchMode = ProductSearchMode.Default)
            => Task.FromResult<IReadOnlyList<Product>>([]);

        public Task<IReadOnlyList<Product>> GetTopSellingAsync(
            int idTienda,
            int take,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Product>>([]);

        public Task<IReadOnlyList<Product>> GetByIdsAsync(
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Product>>(
                products.Where(product => ids.Contains(product.Id)).ToList());

        public Task<Product?> GetByBarcodeAsync(
            string barcode,
            CancellationToken cancellationToken)
            => Task.FromResult<Product?>(null);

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

    private sealed class FakeProductPackageRepository : IProductPackageRepository
    {
        public IReadOnlyList<ProductPackageComponentRequest>? LastComponents { get; private set; }

        public Task<IReadOnlyList<ProductPackageComponentDto>> GetComponentsAsync(
            int tenantId,
            int idProductoPaquete,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProductPackageComponentDto>>([]);

        public Task<IReadOnlyDictionary<int, IReadOnlyList<ProductPackageComponentDto>>> GetComponentsByPackageIdsAsync(
            int tenantId,
            IReadOnlyList<int> ids,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyDictionary<int, IReadOnlyList<ProductPackageComponentDto>>>(
                new Dictionary<int, IReadOnlyList<ProductPackageComponentDto>>());

        public Task ReplaceComponentsAsync(
            int tenantId,
            int idProductoPaquete,
            IReadOnlyList<ProductPackageComponentRequest> components,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastComponents = components;
            return Task.CompletedTask;
        }

        public Task DeleteComponentsAsync(
            int tenantId,
            int idProductoPaquete,
            CancellationToken cancellationToken)
            => Task.CompletedTask;
    }

    private sealed class FakeProductPresentationRepository(
        IReadOnlyList<ProductPresentationDto> presentations)
        : IProductPresentationRepository
    {
        public Task<IReadOnlyList<ProductPresentationDto>> GetByBarcodeAsync(
            int tenantId,
            string barcode,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<ProductPresentationDto>>(
                presentations
                    .Where(item => string.Equals(item.CodigoBarras, barcode, StringComparison.OrdinalIgnoreCase))
                    .ToList());

        public int? LastUpdatedPresentationId { get; private set; }
        public decimal? LastUpdatedPrice { get; private set; }

        public Task<IReadOnlyList<ProductPresentationDto>> GetByProductAsync(
            int tenantId,
            int idProducto,
            bool includeInactive,
            CancellationToken cancellationToken)
            => Task.FromResult(presentations);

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
        {
            LastUpdatedPresentationId = idPresentacion;
            LastUpdatedPrice = precioVenta;
            return Task.FromResult(true);
        }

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

    private sealed class FakeInventoryMovement : IInventoryMovementUseCase
    {
        public StockMovementRequest? LastRequest { get; private set; }

        public Task ExecuteAsync(StockMovementRequest request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.CompletedTask;
        }

        public Task ExecuteInTransactionAsync(StockMovementRequest request, CancellationToken cancellationToken)
        {
            LastRequest = request;
            return Task.CompletedTask;
        }
    }

    private sealed class FakeStockRepository : IStockRepository
    {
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
            => throw new NotSupportedException();

        public Task<int> GetExitTypeIdAsync(string name, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<InventoryMovementTypeOption>> GetMovementTypesAsync(
            StockMovementType tipo,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task CreateReceiptAsync(StockReceiptHeader header, CancellationToken cancellationToken)
            => throw new NotSupportedException();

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
