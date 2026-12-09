using Sbx.Application.Abstractions;
using Sbx.Application.Services;
using Sbx.Application.Tenancy;
using Sbx.Domain.Tenancy;

namespace Sbx.UnitTests;

public class TiendaQueriesTests
{
    [Fact]
    public async Task GetCurrentAsync_ReturnsStoreForAuthenticatedUser()
    {
        var tienda = new Tienda
        {
            IdTienda = 7,
            TenantId = 1,
            NombreRazonSocial = "Tienda Principal",
            Logo = [1, 2, 3]
        };
        var repository = new FakeTiendaRepository(tienda);
        var queries = new TiendaQueries(repository, new FakeCurrentUser());

        var result = await queries.GetCurrentAsync(CancellationToken.None);

        Assert.NotNull(result);
        Assert.Equal(7, result.IdTienda);
        Assert.Equal("Tienda Principal", result.NombreRazonSocial);
        Assert.Equal(new byte[] { 1, 2, 3 }, result.Logo);
        Assert.Equal(7, repository.LastIdTienda);
    }

    [Fact]
    public async Task GetFormOptionsAsync_ReturnsCatalogs()
    {
        var repository = new FakeTiendaRepository(null);
        var queries = new TiendaQueries(repository, new FakeCurrentUser());

        var result = await queries.GetFormOptionsAsync(CancellationToken.None);

        Assert.Same(repository.FormOptions, result);
    }

    private sealed class FakeTiendaRepository(Tienda? tienda) : ITiendaRepository
    {
        public int? LastIdTienda { get; private set; }

        public TiendaFormOptions FormOptions { get; } = new(
            [new TiendaLookupOption(1, "Cédula")],
            [new TiendaLookupOption(2, "Responsable")],
            [new TiendaLookupOption(3, "Régimen")],
            [new TiendaLookupOption(4, "Contribuyente")],
            [new TiendaLookupOption(5, "Colombia")],
            [new TiendaLookupOption(6, "Antioquia", 5)],
            [new TiendaLookupOption(7, "Medellín", 6)],
            [new TiendaLookupOption(8, "N/A")],
            [new TiendaLookupOption(9, "Comercio")]);

        public Task<Tienda?> GetAsync(int idTienda, CancellationToken cancellationToken)
        {
            LastIdTienda = idTienda;
            return Task.FromResult(tienda);
        }

        public Task<bool> UpdateAsync(
            int idTienda,
            TiendaWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<TiendaFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
            => Task.FromResult(FormOptions);
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId => 2;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 7;
        public bool IsAdmin => true;

        public bool HasPermission(string menuUrl, string action) => true;

        public void Set(int userId, int tenantId, string userName, int idTienda)
            => throw new NotSupportedException();

        public void SetAuthorization(bool isAdmin, IEnumerable<string> permissions)
            => throw new NotSupportedException();

        public void Clear() => throw new NotSupportedException();
    }
}
