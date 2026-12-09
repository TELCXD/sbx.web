using Sbx.Application.Abstractions;
using Sbx.Application.Gastos;

namespace Sbx.UnitTests;

public class GastoCatalogoServiceTests
{
    [Fact]
    public async Task CreateCategoriaAsync_WithoutPermission_ThrowsUnauthorized()
    {
        var repository = new FakeGastoCatalogoRepository();
        var service = CreateService(repository, new FakeCurrentUser(isAdmin: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.CreateCategoriaAsync(
                new GastoCatalogoWriteRequest("Servicios", 1, true),
                CancellationToken.None));
    }

    [Fact]
    public async Task CreateCategoriaAsync_Valid_TrimsName()
    {
        var repository = new FakeGastoCatalogoRepository();
        var service = CreateService(repository);

        var created = await service.CreateCategoriaAsync(
            new GastoCatalogoWriteRequest("  Servicios  ", 1, true),
            CancellationToken.None);

        Assert.Equal("Servicios", created.Nombre);
        Assert.Single(repository.Categorias);
    }

    [Fact]
    public async Task CreateCategoriaAsync_DuplicateName_Throws()
    {
        var repository = new FakeGastoCatalogoRepository();
        repository.Categorias.Add(new GastoCategoriaDto(1, "Servicios", 1, true));
        var service = CreateService(repository);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateCategoriaAsync(
                new GastoCatalogoWriteRequest("servicios", 2, true),
                CancellationToken.None));
    }

    [Fact]
    public async Task CreateSubcategoriaAsync_WithMissingCategory_Throws()
    {
        var repository = new FakeGastoCatalogoRepository();
        var service = CreateService(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateSubcategoriaAsync(
                99,
                new GastoCatalogoWriteRequest("Servicios públicos", 1, true),
                CancellationToken.None));
    }

    [Fact]
    public async Task CreateSubcategoriaAsync_Valid_CreatesUnderCategory()
    {
        var repository = new FakeGastoCatalogoRepository();
        repository.Categorias.Add(new GastoCategoriaDto(1, "Gastos operativos", 1, true));
        var service = CreateService(repository);

        var created = await service.CreateSubcategoriaAsync(
            1,
            new GastoCatalogoWriteRequest("Servicios públicos", 1, true),
            CancellationToken.None);

        Assert.Equal(1, created.IdCategoriaGasto);
        Assert.Equal("Servicios públicos", created.Nombre);
    }

    [Fact]
    public async Task CreateDetalleAsync_WithMissingSubcategory_Throws()
    {
        var repository = new FakeGastoCatalogoRepository();
        var service = CreateService(repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateDetalleAsync(
                99,
                new GastoCatalogoWriteRequest("Agua", 1, true),
                CancellationToken.None));
    }

    private static GastoCatalogoService CreateService(
        FakeGastoCatalogoRepository repository,
        ICurrentUser? currentUser = null)
        => new(repository, new FakeClock(), currentUser ?? new FakeCurrentUser());

    private sealed class FakeGastoCatalogoRepository : IGastoCatalogoRepository
    {
        public List<GastoCategoriaDto> Categorias { get; } = [];
        public List<GastoSubcategoriaDto> Subcategorias { get; } = [];
        public List<GastoDetalleDto> Detalles { get; } = [];
        private int _nextId = 1;

        public Task<IReadOnlyList<GastoCategoriaDto>> GetCategoriasAsync(
            bool includeInactive,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<GastoCategoriaDto>>(
                Categorias.Where(item => includeInactive || item.Activo).ToList());

        public Task<IReadOnlyList<GastoSubcategoriaDto>> GetSubcategoriasAsync(
            int idCategoriaGasto,
            bool includeInactive,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<GastoSubcategoriaDto>>(
                Subcategorias
                    .Where(item => item.IdCategoriaGasto == idCategoriaGasto)
                    .Where(item => includeInactive || item.Activo)
                    .ToList());

        public Task<IReadOnlyList<GastoDetalleDto>> GetDetallesAsync(
            int idSubcategoriaGasto,
            bool includeInactive,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<GastoDetalleDto>>(
                Detalles
                    .Where(item => item.IdSubcategoriaGasto == idSubcategoriaGasto)
                    .Where(item => includeInactive || item.Activo)
                    .ToList());

        public Task<GastoCategoriaDto?> GetCategoriaAsync(
            int idCategoriaGasto,
            CancellationToken cancellationToken)
            => Task.FromResult(Categorias.FirstOrDefault(item => item.Id == idCategoriaGasto));

        public Task<GastoSubcategoriaDto?> GetSubcategoriaAsync(
            int idSubcategoriaGasto,
            CancellationToken cancellationToken)
            => Task.FromResult(Subcategorias.FirstOrDefault(item => item.Id == idSubcategoriaGasto));

        public Task<GastoDetalleDto?> GetDetalleAsync(
            int idDetalleGasto,
            CancellationToken cancellationToken)
            => Task.FromResult(Detalles.FirstOrDefault(item => item.Id == idDetalleGasto));

        public Task<GastoDetallePathDto?> GetDetallePathAsync(
            int idDetalleGasto,
            CancellationToken cancellationToken)
            => Task.FromResult<GastoDetallePathDto?>(null);

        public Task<int> CreateCategoriaAsync(
            string nombre,
            int orden,
            bool activo,
            int idUser,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var id = _nextId++;
            Categorias.Add(new GastoCategoriaDto(id, nombre, orden, activo));
            return Task.FromResult(id);
        }

        public Task<bool> UpdateCategoriaAsync(
            int idCategoriaGasto,
            string nombre,
            int orden,
            bool activo,
            int idUser,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var index = Categorias.FindIndex(item => item.Id == idCategoriaGasto);
            if (index < 0)
            {
                return Task.FromResult(false);
            }

            Categorias[index] = new GastoCategoriaDto(idCategoriaGasto, nombre, orden, activo);
            return Task.FromResult(true);
        }

        public Task<int> CreateSubcategoriaAsync(
            int idCategoriaGasto,
            string nombre,
            int orden,
            bool activo,
            int idUser,
            DateTime now,
            CancellationToken cancellationToken)
        {
            var id = _nextId++;
            var categoria = Categorias.First(item => item.Id == idCategoriaGasto);
            Subcategorias.Add(new GastoSubcategoriaDto(
                id,
                idCategoriaGasto,
                categoria.Nombre,
                nombre,
                orden,
                activo));
            return Task.FromResult(id);
        }

        public Task<bool> UpdateSubcategoriaAsync(
            int idSubcategoriaGasto,
            string nombre,
            int orden,
            bool activo,
            int idUser,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<int> CreateDetalleAsync(
            int idSubcategoriaGasto,
            string nombre,
            int orden,
            bool activo,
            int idUser,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(0);

        public Task<bool> UpdateDetalleAsync(
            int idDetalleGasto,
            string nombre,
            int orden,
            bool activo,
            int idUser,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<bool> CategoriaNombreExistsAsync(
            string nombre,
            int? excludeId,
            CancellationToken cancellationToken)
            => Task.FromResult(Categorias.Any(item =>
                string.Equals(item.Nombre, nombre, StringComparison.OrdinalIgnoreCase)
                && (excludeId is null || item.Id != excludeId)));

        public Task<bool> SubcategoriaNombreExistsAsync(
            int idCategoriaGasto,
            string nombre,
            int? excludeId,
            CancellationToken cancellationToken)
            => Task.FromResult(Subcategorias.Any(item =>
                item.IdCategoriaGasto == idCategoriaGasto
                && string.Equals(item.Nombre, nombre, StringComparison.OrdinalIgnoreCase)
                && (excludeId is null || item.Id != excludeId)));

        public Task<bool> DetalleNombreExistsAsync(
            int idSubcategoriaGasto,
            string nombre,
            int? excludeId,
            CancellationToken cancellationToken)
            => Task.FromResult(Detalles.Any(item =>
                item.IdSubcategoriaGasto == idSubcategoriaGasto
                && string.Equals(item.Nombre, nombre, StringComparison.OrdinalIgnoreCase)
                && (excludeId is null || item.Id != excludeId)));
    }

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc));

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateOnly(2026, 11, 30));
    }

    private sealed class FakeCurrentUser(bool isAdmin = true) : ICurrentUser
    {
        public int? UserId => 1;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin => isAdmin;

        public bool HasPermission(string menuUrl, string action) => isAdmin;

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
