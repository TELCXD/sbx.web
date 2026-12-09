using Sbx.Application.Abstractions;
using Sbx.Application.Services;
using Sbx.Application.Tenancy;
using Sbx.Domain.Tenancy;

namespace Sbx.UnitTests;

public class TiendaUpdateHandlerTests
{
    private static readonly DateTime NowValue = new(2026, 11, 28, 10, 30, 0, DateTimeKind.Utc);

    [Fact]
    public async Task UpdateAsync_NormalizesTextAndSetsAudit()
    {
        var repository = new FakeTiendaRepository { UpdateResult = true };
        var handler = new TiendaUpdateHandler(repository, new FakeClock(), new FakeCurrentUser());
        var request = ValidRequest() with
        {
            NumeroDocumento = "  900123456  ",
            NombreRazonSocial = "  Tienda Principal  ",
            CorreoDistribucion = "  ",
            Telefono = " 3001234567 ",
            Direccion = "  Carrera 1  "
        };

        await handler.UpdateAsync(request, 7, CancellationToken.None);

        Assert.NotNull(repository.LastRequest);
        Assert.Equal(7, repository.LastIdTienda);
        Assert.Equal("900123456", repository.LastRequest.NumeroDocumento);
        Assert.Equal("Tienda Principal", repository.LastRequest.NombreRazonSocial);
        Assert.Null(repository.LastRequest.CorreoDistribucion);
        Assert.Equal("3001234567", repository.LastRequest.Telefono);
        Assert.Equal("Carrera 1", repository.LastRequest.Direccion);
        Assert.Equal(2, repository.LastIdUserAction);
        Assert.Equal(NowValue, repository.LastNow);
    }

    [Fact]
    public async Task UpdateAsync_RejectsStoreOutsideCurrentUser()
    {
        var repository = new FakeTiendaRepository { UpdateResult = true };
        var handler = new TiendaUpdateHandler(repository, new FakeClock(), new FakeCurrentUser());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.UpdateAsync(ValidRequest(), 8, CancellationToken.None));

        Assert.Equal("La tienda no pertenece al usuario autenticado.", exception.Message);
        Assert.Null(repository.LastRequest);
    }

    [Fact]
    public async Task UpdateAsync_ThrowsWhenStoreDoesNotExist()
    {
        var repository = new FakeTiendaRepository { UpdateResult = false };
        var handler = new TiendaUpdateHandler(repository, new FakeClock(), new FakeCurrentUser());

        var exception = await Assert.ThrowsAsync<InvalidOperationException>(
            () => handler.UpdateAsync(ValidRequest(), 7, CancellationToken.None));

        Assert.Equal("No se encontró la tienda.", exception.Message);
    }

    [Fact]
    public async Task UpdateAsync_RequiresNombreRazonSocial()
    {
        var repository = new FakeTiendaRepository { UpdateResult = true };
        var handler = new TiendaUpdateHandler(repository, new FakeClock(), new FakeCurrentUser());

        await Assert.ThrowsAsync<ArgumentException>(
            () => handler.UpdateAsync(ValidRequest() with { NombreRazonSocial = "  " }, 7, CancellationToken.None));

        Assert.Null(repository.LastRequest);
    }

    private static TiendaWriteRequest ValidRequest()
        => new(
            1,
            "900123456",
            "Tienda Principal",
            2,
            3,
            4,
            "correo@example.com",
            "3001234567",
            "Carrera 1",
            5,
            6,
            7,
            8,
            9,
            [4, 5]);

    private sealed class FakeTiendaRepository : ITiendaRepository
    {
        public bool UpdateResult { get; init; }
        public int? LastIdTienda { get; private set; }
        public TiendaWriteRequest? LastRequest { get; private set; }
        public int LastIdUserAction { get; private set; }
        public DateTime LastNow { get; private set; }

        public Task<Tienda?> GetAsync(int idTienda, CancellationToken cancellationToken)
            => Task.FromResult<Tienda?>(null);

        public Task<bool> UpdateAsync(
            int idTienda,
            TiendaWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastIdTienda = idTienda;
            LastRequest = request;
            LastIdUserAction = idUserAction;
            LastNow = now;
            return Task.FromResult(UpdateResult);
        }

        public Task<TiendaFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
            => Task.FromResult(new TiendaFormOptions([], [], [], [], [], [], [], [], []));
    }

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(NowValue);

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(DateOnly.FromDateTime(NowValue));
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
