using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;
using Sbx.Domain.Catalog;

namespace Sbx.UnitTests;

public class ProductCommandsTests
{
    private static readonly DateTime Now = new(2026, 11, 28, 10, 30, 0, DateTimeKind.Utc);

    [Fact]
    public async Task CreateAsync_NormalizesRequestAndReturnsNewId()
    {
        var repository = new FakeProductRepository { CreateResult = 42 };
        var commands = new ProductCommands(repository, new FakeClock(), CurrentUser(7));

        var id = await commands.CreateAsync(
            new CreateProductRequest(
                " sku-1 ",
                "  ",
                "  Producto  ",
                " individual ",
                10m,
                20m,
                19m,
                true,
                1,
                null,
                2,
                null),
            CancellationToken.None);

        Assert.Equal(42, id);
        Assert.Equal("sku-1", repository.CreatedRequest!.Sku);
        Assert.Null(repository.CreatedRequest.Barcode);
        Assert.Equal("Producto", repository.CreatedRequest.Name);
        Assert.Equal(ProductTypes.Individual, repository.CreatedRequest.TipoProducto);
        Assert.Equal(7, repository.CreatedUserId);
        Assert.Equal(Now, repository.CreatedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task CreateAsync_RejectsBlankName(string name)
    {
        var repository = new FakeProductRepository { CreateResult = 1 };
        var commands = new ProductCommands(repository, new FakeClock(), CurrentUser(7));

        var request = ValidRequest() with { Name = name };

        await Assert.ThrowsAsync<ArgumentException>(
            () => commands.CreateAsync(request, CancellationToken.None));
        Assert.Null(repository.CreatedRequest);
    }

    [Fact]
    public async Task CreateAsync_RejectsTaxRateAboveOneHundred()
    {
        var repository = new FakeProductRepository { CreateResult = 1 };
        var commands = new ProductCommands(repository, new FakeClock(), CurrentUser(7));

        var request = ValidRequest() with { TaxRate = 100.01m };

        await Assert.ThrowsAsync<ArgumentException>(
            () => commands.CreateAsync(request, CancellationToken.None));
        Assert.Null(repository.CreatedRequest);
    }

    [Fact]
    public async Task CreateAsync_RejectsStockMaximumBelowMinimum()
    {
        var repository = new FakeProductRepository { CreateResult = 1 };
        var commands = new ProductCommands(repository, new FakeClock(), CurrentUser(7));

        var request = ValidRequest() with
        {
            StockMinimo = 10m,
            StockMaximo = 5m
        };

        await Assert.ThrowsAsync<ArgumentException>(
            () => commands.CreateAsync(request, CancellationToken.None));
        Assert.Null(repository.CreatedRequest);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("bien")]
    public async Task CreateAsync_RejectsInvalidProductType(string? tipoProducto)
    {
        var repository = new FakeProductRepository { CreateResult = 1 };
        var commands = new ProductCommands(repository, new FakeClock(), CurrentUser(7));

        var request = ValidRequest() with { TipoProducto = tipoProducto };

        await Assert.ThrowsAsync<ArgumentException>(
            () => commands.CreateAsync(request, CancellationToken.None));
        Assert.Null(repository.CreatedRequest);
    }

    [Fact]
    public async Task DeleteAsync_WithoutPermission_ThrowsUnauthorized()
    {
        var repository = new FakeProductRepository();
        var user = new FakeCurrentUser(isAdmin: false);
        user.Set(1, 1, "cajero1", 1);
        var commands = new ProductCommands(repository, new FakeClock(), user);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => commands.DeleteAsync(1, CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_RejectsMissingTenant()    {
        var repository = new FakeProductRepository { CreateResult = 1 };
        var commands = new ProductCommands(repository, new FakeClock(), new FakeCurrentUser());

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => commands.CreateAsync(ValidRequest(), CancellationToken.None));
        Assert.Null(repository.CreatedRequest);
    }

    [Fact]
    public async Task CreateAsync_CanonicalizesGrupo()
    {
        var repository = new FakeProductRepository { CreateResult = 42 };
        var commands = new ProductCommands(repository, new FakeClock(), CurrentUser(7));

        await commands.CreateAsync(
            ValidRequest() with { TipoProducto = " grupo " },
            CancellationToken.None);

        Assert.Equal(ProductTypes.Grupo, repository.CreatedRequest!.TipoProducto);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsWhenProductWasNotUpdated()
    {
        var repository = new FakeProductRepository { UpdateResult = false };
        var commands = new ProductCommands(repository, new FakeClock(), CurrentUser(7));

        await Assert.ThrowsAsync<InvalidOperationException>(
            () => commands.UpdateAsync(3, ValidUpdateRequest(), CancellationToken.None));
    }

    [Fact]
    public async Task DeleteAsync_AppliesSoftDeleteWithAudit()
    {
        var repository = new FakeProductRepository { SoftDeleteResult = true };
        var commands = new ProductCommands(repository, new FakeClock(), CurrentUser(7));

        await commands.DeleteAsync(9, CancellationToken.None);

        Assert.Equal(9, repository.DeletedId);
        Assert.Equal(7, repository.DeletedUserId);
        Assert.Equal(Now, repository.DeletedAt);
    }

    [Fact]
    public async Task RestoreAsync_AppliesRestoreWithAudit()
    {
        var repository = new FakeProductRepository { RestoreResult = true };
        var commands = new ProductCommands(repository, new FakeClock(), CurrentUser(7));

        await commands.RestoreAsync(9, CancellationToken.None);

        Assert.Equal(9, repository.RestoredId);
        Assert.Equal(7, repository.RestoredUserId);
        Assert.Equal(Now, repository.RestoredAt);
    }

    [Fact]
    public async Task RestoreAsync_WithoutPermission_ThrowsUnauthorized()
    {
        var repository = new FakeProductRepository();
        var user = new FakeCurrentUser(isAdmin: false);
        user.Set(1, 1, "cajero1", 1);
        var commands = new ProductCommands(repository, new FakeClock(), user);

        await Assert.ThrowsAsync<UnauthorizedAccessException>(
            () => commands.RestoreAsync(1, CancellationToken.None));
    }

    private static CreateProductRequest ValidRequest()
        => new("SKU-1", null, "Producto", ProductTypes.Individual, 1m, 2m, 19m, true, 1, null, 2, null);

    private static UpdateProductRequest ValidUpdateRequest()
        => new("SKU-1", null, "Producto", ProductTypes.Individual, 1m, 2m, 19m, true, 1, null, 2, null);

    private static ICurrentUser CurrentUser(int id)
    {
        var user = new FakeCurrentUser();
        user.Set(id, 1, "admin", 1);
        return user;
    }

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(NowValue);

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(DateOnly.FromDateTime(NowValue));

        private static DateTime NowValue => new(2026, 11, 28, 10, 30, 0, DateTimeKind.Utc);
    }

    private sealed class FakeCurrentUser(bool isAdmin = true) : ICurrentUser
    {
        public int? UserId { get; private set; }
        public int? TenantId { get; private set; }
        public string UserName { get; private set; } = string.Empty;
        public int? IdTienda { get; private set; }
        public bool IsAdmin => isAdmin;

        public bool HasPermission(string menuUrl, string action) => isAdmin;

        public void Set(int userId, int tenantId, string userName, int idTienda)
        {
            UserId = userId;
            TenantId = tenantId;
            UserName = userName;
            IdTienda = idTienda;
        }

        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions)
        {
        }

        public void Clear()
        {
            UserId = null;
            TenantId = null;
            UserName = string.Empty;
            IdTienda = null;
        }
    }

    private sealed class FakeProductRepository : IProductRepository
    {
        public Task<Product?> GetByBarcodeAsync(string barcode, CancellationToken cancellationToken)
            => Task.FromResult<Product?>(null);

        public int CreateResult { get; init; }
        public bool UpdateResult { get; init; }
        public bool SoftDeleteResult { get; init; }
        public bool RestoreResult { get; init; }
        public ProductWriteRequest? CreatedRequest { get; private set; }
        public int CreatedUserId { get; private set; }
        public DateTime CreatedAt { get; private set; }
        public int DeletedId { get; private set; }
        public int DeletedUserId { get; private set; }
        public DateTime DeletedAt { get; private set; }
        public int RestoredId { get; private set; }
        public int RestoredUserId { get; private set; }
        public DateTime RestoredAt { get; private set; }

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
            => Task.FromResult<IReadOnlyList<Product>>([]);

        public Task<int> CreateAsync(
            ProductWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            CreatedRequest = request;
            CreatedUserId = idUserAction;
            CreatedAt = now;
            return Task.FromResult(CreateResult);
        }

        public Task<bool> UpdateAsync(
            int id,
            ProductWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(UpdateResult);

        public Task<bool> SoftDeleteAsync(
            int id,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            DeletedId = id;
            DeletedUserId = idUserAction;
            DeletedAt = now;
            return Task.FromResult(SoftDeleteResult);
        }

        public Task<bool> RestoreAsync(
            int id,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            RestoredId = id;
            RestoredUserId = idUserAction;
            RestoredAt = now;
            return Task.FromResult(RestoreResult);
        }

        public Task<PricingData> GetPricingDataAsync(
            int idProducto,
            int? idCliente,
            CancellationToken cancellationToken)
            => Task.FromResult(new PricingData(null, null, null, null, null, null));

        public Task<ProductFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
            => Task.FromResult(new ProductFormOptions([], [], [], []));
    }
}
