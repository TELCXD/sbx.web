using Sbx.Application.Abstractions;
using Sbx.Application.Gastos;

namespace Sbx.UnitTests;

public class GastoServiceTests
{
    [Fact]
    public async Task CreateAsync_WithoutPermission_ThrowsUnauthorized()
    {
        var (service, repository, _) = CreateService(new FakeCurrentUser(userId: 5, isAdmin: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.CreateAsync(ValidRequest(), CancellationToken.None));

        Assert.Null(repository.LastCreate);
    }

    [Fact]
    public async Task CreateAsync_WithZeroAmount_Throws()
    {
        var (service, repository, _) = CreateService();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(ValidRequest() with { Amount = 0m }, CancellationToken.None));

        Assert.Null(repository.LastCreate);
    }

    [Fact]
    public async Task CreateAsync_WithFutureDate_Throws()
    {
        var (service, repository, _) = CreateService();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(
                ValidRequest() with { Fecha = new DateTime(2026, 12, 1) },
                CancellationToken.None));

        Assert.Null(repository.LastCreate);
    }

    [Fact]
    public async Task CreateAsync_WithMismatchedHierarchy_Throws()
    {
        var (service, repository, catalog) = CreateService();
        catalog.Path = Path() with { IdCategoriaGasto = 99 };

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(ValidRequest(), CancellationToken.None));

        Assert.Null(repository.LastCreate);
    }

    [Fact]
    public async Task CreateAsync_Valid_UsesAuthenticatedUserAndResolvesNames()
    {
        var user = new FakeCurrentUser(userId: 5, isAdmin: false);
        user.Permissions.Add("gastos:create");
        var (service, repository, _) = CreateService(user);

        await service.CreateAsync(ValidRequest(), CancellationToken.None);

        Assert.NotNull(repository.LastCreate);
        Assert.Equal(5, repository.LastCreateUser);
        Assert.Equal("Gastos operativos", repository.LastCreate.Category);
        Assert.Equal("Servicios públicos", repository.LastCreate.Subcategory);
        Assert.Equal("Agua", repository.LastCreate.Detail);
    }

    [Fact]
    public async Task ListAsync_AsCashier_FiltersByAuthenticatedUser()
    {
        var user = new FakeCurrentUser(userId: 5, isAdmin: false);
        user.Permissions.Add("gastos:read");
        var (service, repository, _) = CreateService(user);

        await service.ListAsync(
            1,
            new GastoFilter(null, null, null, null, null, null, null, null, 100),
            CancellationToken.None);

        Assert.Equal(5, repository.LastListUser);
    }

    [Fact]
    public async Task ListAsync_AsAdmin_DoesNotFilterByUser()
    {
        var (service, repository, _) = CreateService(new FakeCurrentUser(userId: 5, isAdmin: true));

        await service.ListAsync(
            1,
            new GastoFilter(null, null, null, null, null, null, null, null, 100),
            CancellationToken.None);

        Assert.Null(repository.LastListUser);
    }

    [Fact]
    public async Task UpdateAsync_WhenGastoIsNotVisible_Throws()
    {
        repositoryGasto = null;
        var (service, _, _) = CreateService();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.UpdateAsync(9, ValidRequest(), CancellationToken.None));
    }

    [Fact]
    public async Task VoidAsync_WhenAlreadyVoided_Throws()
    {
        repositoryGasto = Gasto("ANULADO");
        var (service, _, _) = CreateService();

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.VoidAsync(new VoidGastoCommand(1, 9, "Duplicado"), CancellationToken.None));
    }

    [Fact]
    public async Task VoidAsync_AsAdmin_PassesNoUserFilterAndAuditsAdmin()
    {
        repositoryGasto = Gasto("REGISTRADO");
        var (service, repository, _) = CreateService(new FakeCurrentUser(userId: 1, isAdmin: true));

        await service.VoidAsync(new VoidGastoCommand(1, 9, "Duplicado"), CancellationToken.None);

        Assert.Null(repository.LastVoidUserFilter);
        Assert.Equal(1, repository.LastVoidedBy);
    }

    private GastoDto? repositoryGasto = Gasto("REGISTRADO");

    private (GastoService Service, FakeGastoRepository Repository, FakeGastoCatalogoRepository Catalog) CreateService(
        ICurrentUser? currentUser = null)
    {
        var repository = new FakeGastoRepository { Gasto = repositoryGasto };
        var catalog = new FakeGastoCatalogoRepository { Path = Path() };
        return (
            new GastoService(repository, catalog, new FakeClock(), currentUser ?? new FakeCurrentUser()),
            repository,
            catalog);
    }

    private static GastoWriteRequest ValidRequest()
        => new(
            1,
            new DateTime(2026, 11, 29),
            1,
            1,
            1,
            string.Empty,
            string.Empty,
            string.Empty,
            15_000m,
            null,
            "REC-001");

    private static GastoDetallePathDto Path()
        => new(1, 1, 1, "Gastos operativos", "Servicios públicos", "Agua");

    private static GastoDto Gasto(string state = "REGISTRADO")
        => new(
            9,
            1,
            1,
            1,
            1,
            new DateTime(2026, 11, 29),
            "Gastos operativos",
            "Servicios públicos",
            "Agua",
            null,
            null,
            "REC-001",
            15_000m,
            state,
            5,
            "cajero",
            new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc),
            null,
            null,
            null,
            null);

    private sealed class FakeGastoRepository : IGastoRepository
    {
        public GastoDto? Gasto { get; set; }
        public GastoWriteRequest? LastCreate { get; private set; }
        public int LastCreateUser { get; private set; }
        public int? LastListUser { get; private set; }
        public int? LastVoidUserFilter { get; private set; }
        public int LastVoidedBy { get; private set; }

        public Task<int> CreateAsync(
            int idTienda,
            int idUser,
            GastoWriteRequest request,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastCreate = request;
            LastCreateUser = idUser;
            return Task.FromResult(Gasto?.Id ?? 9);
        }

        public Task<GastoDto?> GetByIdAsync(
            int idTienda,
            int gastoId,
            int? idUser,
            CancellationToken cancellationToken)
            => Task.FromResult(Gasto);

        public Task<bool> UpdateAsync(
            int idTienda,
            int gastoId,
            int? idUser,
            GastoWriteRequest request,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<bool> VoidAsync(
            int idTienda,
            int gastoId,
            int? idUser,
            int voidedBy,
            string? reason,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastVoidUserFilter = idUser;
            LastVoidedBy = voidedBy;
            return Task.FromResult(true);
        }

        public Task<IReadOnlyList<GastoDto>> ListAsync(
            int idTienda,
            int? idUser,
            GastoFilter filter,
            CancellationToken cancellationToken)
        {
            LastListUser = idUser;
            return Task.FromResult<IReadOnlyList<GastoDto>>([]);
        }

        public Task<IReadOnlyList<GastoSupplierLookupItem>> SearchSuppliersAsync(
            string? term,
            int take,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<GastoSupplierLookupItem>>([]);
    }

    private sealed class FakeGastoCatalogoRepository : IGastoCatalogoRepository
    {
        public GastoDetallePathDto? Path { get; set; }

        public Task<GastoDetallePathDto?> GetDetallePathAsync(
            int idDetalleGasto,
            CancellationToken cancellationToken)
            => Task.FromResult(Path);

        public Task<IReadOnlyList<GastoCategoriaDto>> GetCategoriasAsync(
            bool includeInactive,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<GastoSubcategoriaDto>> GetSubcategoriasAsync(
            int idCategoriaGasto,
            bool includeInactive,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<IReadOnlyList<GastoDetalleDto>> GetDetallesAsync(
            int idSubcategoriaGasto,
            bool includeInactive,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<GastoCategoriaDto?> GetCategoriaAsync(
            int idCategoriaGasto,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<GastoSubcategoriaDto?> GetSubcategoriaAsync(
            int idSubcategoriaGasto,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<GastoDetalleDto?> GetDetalleAsync(
            int idDetalleGasto,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CreateCategoriaAsync(
            string nombre, int orden, bool activo, int idUser, DateTime now, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> UpdateCategoriaAsync(
            int idCategoriaGasto, string nombre, int orden, bool activo, int idUser, DateTime now, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CreateSubcategoriaAsync(
            int idCategoriaGasto, string nombre, int orden, bool activo, int idUser, DateTime now, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> UpdateSubcategoriaAsync(
            int idSubcategoriaGasto, string nombre, int orden, bool activo, int idUser, DateTime now, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CreateDetalleAsync(
            int idSubcategoriaGasto, string nombre, int orden, bool activo, int idUser, DateTime now, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> UpdateDetalleAsync(
            int idDetalleGasto, string nombre, int orden, bool activo, int idUser, DateTime now, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> CategoriaNombreExistsAsync(
            string nombre, int? excludeId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> SubcategoriaNombreExistsAsync(
            int idCategoriaGasto, string nombre, int? excludeId, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<bool> DetalleNombreExistsAsync(
            int idSubcategoriaGasto, string nombre, int? excludeId, CancellationToken cancellationToken)
            => throw new NotSupportedException();
    }

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc));

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateOnly(2026, 11, 30));
    }

    private sealed class FakeCurrentUser(int userId = 1, bool isAdmin = true) : ICurrentUser
    {
        public HashSet<string> Permissions { get; } = new(StringComparer.OrdinalIgnoreCase);
        public int? UserId => userId;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin => isAdmin;

        public bool HasPermission(string menuUrl, string action)
            => isAdmin || Permissions.Contains($"{menuUrl}:{action}");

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
}
