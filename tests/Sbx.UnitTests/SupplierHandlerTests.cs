using Sbx.Application.Abstractions;
using Sbx.Application.Suppliers;

namespace Sbx.UnitTests;

public class SupplierHandlerTests
{
    [Fact]
    public async Task CreateAsync_NormalizesAndCreates()
    {
        var repository = new FakeSupplierRepository();
        var handler = new CreateSupplierHandler(new FakeClock(), new FakeCurrentUser(), repository);

        var id = await handler.ExecuteAsync(
            new SupplierWriteRequest(
                1,
                "  12345678901  ",
                "  Proveedor prueba  ",
                "  Calle 1  ",
                "  ",
                "  proveedor@test.com  ",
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
        Assert.Equal("12345678901", repository.Created.NumeroDocumento);
        Assert.Equal("Proveedor prueba", repository.Created.NombreRazonSocial);
        Assert.Equal("Calle 1", repository.Created.Direccion);
        Assert.Null(repository.Created.Telefono);
        Assert.Equal("proveedor@test.com", repository.Created.Email);
        Assert.Null(repository.Created.IdTipoResponsabilidad);
        Assert.Null(repository.Created.IdCountry);
    }

    [Fact]
    public async Task CreateAsync_RejectsDocumentLongerThanElevenCharacters()
    {
        var handler = new CreateSupplierHandler(
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeSupplierRepository());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.ExecuteAsync(
                new SupplierWriteRequest(1, "123456789012", "Proveedor", null, null, null, true, null, null, null, null, null, null),
                CancellationToken.None));
    }

    [Fact]
    public async Task UpdateAsync_RejectsRenamingDefaultSupplier()
    {
        var repository = new FakeSupplierRepository
        {
            Existing = CreateDefaultSupplier()
        };
        var handler = new UpdateSupplierHandler(new FakeClock(), new FakeCurrentUser(), repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                1,
                new SupplierWriteRequest(1, "111", "Otro nombre", null, null, null, true, 1, 1, 1, 1, 31, 1081),
                CancellationToken.None));
    }

    [Fact]
    public async Task UpdateAsync_RejectsDeactivatingDefaultSupplier()
    {
        var repository = new FakeSupplierRepository
        {
            Existing = CreateDefaultSupplier()
        };
        var handler = new UpdateSupplierHandler(new FakeClock(), new FakeCurrentUser(), repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                1,
                new SupplierWriteRequest(1, "111", "N/A", null, null, null, false, 1, 1, 1, 1, 31, 1081),
                CancellationToken.None));
    }

    [Fact]
    public async Task SetActiveAsync_RejectsDeactivatingDefaultSupplier()
    {
        var repository = new FakeSupplierRepository { IsDefault = true };
        var handler = new SetSupplierActiveHandler(new FakeClock(), new FakeCurrentUser(), repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(1, false, CancellationToken.None));
    }

    [Fact]
    public async Task SetActiveAsync_DeactivatesNormalSupplier()
    {
        var repository = new FakeSupplierRepository { IsDefault = false };
        var handler = new SetSupplierActiveHandler(new FakeClock(), new FakeCurrentUser(), repository);

        await handler.ExecuteAsync(5, false, CancellationToken.None);

        Assert.Equal(5, repository.LastActiveSupplierId);
        Assert.False(repository.LastActiveValue);
    }

    private static SupplierDetailsDto CreateDefaultSupplier()
        => new(
            1,
            1,
            "111",
            "N/A",
            null,
            null,
            null,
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

    private sealed class FakeSupplierRepository : ISupplierRepository
    {
        public SupplierWriteRequest? Created { get; private set; }
        public SupplierDetailsDto? Existing { get; init; }
        public bool IsDefault { get; init; }
        public int? LastActiveSupplierId { get; private set; }
        public bool LastActiveValue { get; private set; }

        public Task<IReadOnlyList<SupplierRecordListItem>> ListAsync(
            string? term,
            bool? active,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<SupplierDetailsDto?> GetByIdAsync(
            int idProveedor,
            CancellationToken cancellationToken)
            => Task.FromResult(Existing);

        public Task<SupplierFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CreateAsync(
            SupplierWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            Created = request;
            return Task.FromResult(42);
        }

        public Task<bool> UpdateAsync(
            int idProveedor,
            SupplierWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<bool> SetActiveAsync(
            int idProveedor,
            bool active,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastActiveSupplierId = idProveedor;
            LastActiveValue = active;
            return Task.FromResult(true);
        }

        public Task<bool> IsDefaultSupplierAsync(
            int idProveedor,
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
