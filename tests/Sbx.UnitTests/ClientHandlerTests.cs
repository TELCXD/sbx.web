using Sbx.Application.Abstractions;
using Sbx.Application.Clients;

namespace Sbx.UnitTests;

public class ClientHandlerTests
{
    [Fact]
    public async Task CreateAsync_NormalizesAndCreates()
    {
        var repository = new FakeClientRepository();
        var handler = new CreateClientHandler(new FakeClock(), new FakeCurrentUser(), repository);

        var id = await handler.ExecuteAsync(
            new ClientWriteRequest(
                1,
                "  12345  ",
                "  Cliente prueba  ",
                "  Calle 1  ",
                "  ",
                "  cliente@test.com  ",
                1,
                true,
                0,
                0,
                0,
                0,
                0,
                0),
            CancellationToken.None);

        Assert.Equal(42, id);
        Assert.NotNull(repository.Created);
        Assert.Equal("12345", repository.Created.NumeroDocumento);
        Assert.Equal("Cliente prueba", repository.Created.NombreRazonSocial);
        Assert.Equal("Calle 1", repository.Created.Direccion);
        Assert.Null(repository.Created.Telefono);
        Assert.Equal("cliente@test.com", repository.Created.Email);
        Assert.Null(repository.Created.IdTipoResponsabilidad);
        Assert.Null(repository.Created.IdCountry);
    }

    [Fact]
    public async Task CreateAsync_RejectsMissingDocument()
    {
        var handler = new CreateClientHandler(
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeClientRepository());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.ExecuteAsync(
                new ClientWriteRequest(1, "  ", "Cliente", null, null, null, 1, true, null, null, null, null, null, null),
                CancellationToken.None));
    }

    [Fact]
    public async Task UpdateAsync_RejectsRenamingDefaultClient()
    {
        var repository = new FakeClientRepository
        {
            Existing = CreateDefaultClient()
        };
        var handler = new UpdateClientHandler(new FakeClock(), new FakeCurrentUser(), repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                1,
                new ClientWriteRequest(1, "222222222222", "Otro nombre", null, null, null, 1, true, null, null, null, null, null, null),
                CancellationToken.None));
    }

    [Fact]
    public async Task UpdateAsync_RejectsDeactivatingDefaultClient()
    {
        var repository = new FakeClientRepository
        {
            Existing = CreateDefaultClient()
        };
        var handler = new UpdateClientHandler(new FakeClock(), new FakeCurrentUser(), repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                1,
                new ClientWriteRequest(1, "222222222222", "Consumidor final", null, null, null, 1, false, null, null, null, null, null, null),
                CancellationToken.None));
    }

    [Fact]
    public async Task SetActiveAsync_RejectsDeactivatingDefaultClient()
    {
        var repository = new FakeClientRepository { IsDefault = true };
        var handler = new SetClientActiveHandler(new FakeClock(), new FakeCurrentUser(), repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(1, false, CancellationToken.None));
    }

    [Fact]
    public async Task SetActiveAsync_DeactivatesNormalClient()
    {
        var repository = new FakeClientRepository { IsDefault = false };
        var handler = new SetClientActiveHandler(new FakeClock(), new FakeCurrentUser(), repository);

        await handler.ExecuteAsync(5, false, CancellationToken.None);

        Assert.Equal(5, repository.LastActiveClientId);
        Assert.False(repository.LastActiveValue);
    }

    private static ClientDetailsDto CreateDefaultClient()
        => new(
            1,
            1,
            "222222222222",
            "Consumidor final",
            null,
            null,
            null,
            1,
            true,
            1,
            1,
            1,
            1,
            31,
            1081,
            new DateTime(2026, 1, 1),
            null,
            true);

    private sealed class FakeClientRepository : IClientRepository
    {
        public ClientWriteRequest? Created { get; private set; }
        public ClientDetailsDto? Existing { get; init; }
        public bool IsDefault { get; init; }
        public int? LastActiveClientId { get; private set; }
        public bool LastActiveValue { get; private set; }

        public Task<IReadOnlyList<ClientRecordListItem>> ListAsync(
            string? term,
            bool? active,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<ClientDetailsDto?> GetByIdAsync(
            int idCliente,
            CancellationToken cancellationToken)
            => Task.FromResult(Existing);

        public Task<ClientFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CreateAsync(
            ClientWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            Created = request;
            return Task.FromResult(42);
        }

        public Task<bool> UpdateAsync(
            int idCliente,
            ClientWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<bool> SetActiveAsync(
            int idCliente,
            bool active,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastActiveClientId = idCliente;
            LastActiveValue = active;
            return Task.FromResult(true);
        }

        public Task<bool> IsDefaultClientAsync(
            int idCliente,
            CancellationToken cancellationToken)
            => Task.FromResult(IsDefault);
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

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc));

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateOnly(2026, 12, 1));
    }
}
