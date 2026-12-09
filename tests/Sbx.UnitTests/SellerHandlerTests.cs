using Sbx.Application.Abstractions;
using Sbx.Application.Sellers;

namespace Sbx.UnitTests;

public class SellerHandlerTests
{
    [Fact]
    public async Task CreateAsync_NormalizesAndCreates()
    {
        var repository = new FakeSellerRepository();
        var handler = new CreateSellerHandler(new FakeClock(), new FakeCurrentUser(), repository);

        var id = await handler.ExecuteAsync(
            new SellerWriteRequest(
                1,
                "  12345  ",
                "  Vendedor prueba  ",
                "  Apellido  ",
                "  Calle 1  ",
                "  ",
                "  vendedor@test.com  ",
                true),
            CancellationToken.None);

        Assert.Equal(42, id);
        Assert.NotNull(repository.Created);
        Assert.Equal("12345", repository.Created.NumeroDocumento);
        Assert.Equal("Vendedor prueba", repository.Created.Nombre);
        Assert.Equal("Apellido", repository.Created.Apellido);
        Assert.Equal("Calle 1", repository.Created.Direccion);
        Assert.Null(repository.Created.Telefono);
        Assert.Equal("vendedor@test.com", repository.Created.Email);
    }

    [Fact]
    public async Task CreateAsync_RejectsMissingDocument()
    {
        var handler = new CreateSellerHandler(
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeSellerRepository());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.ExecuteAsync(
                new SellerWriteRequest(1, " ", "Vendedor", null, null, null, null, true),
                CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_RejectsDuplicateDocument()
    {
        var handler = new CreateSellerHandler(
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeSellerRepository { DocumentInUse = true });

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                new SellerWriteRequest(1, "12345", "Vendedor", null, null, null, null, true),
                CancellationToken.None));
    }

    [Fact]
    public async Task CreateAsync_RejectsInvalidEmail()
    {
        var handler = new CreateSellerHandler(
            new FakeClock(),
            new FakeCurrentUser(),
            new FakeSellerRepository());

        await Assert.ThrowsAsync<ArgumentException>(() =>
            handler.ExecuteAsync(
                new SellerWriteRequest(1, "12345", "Vendedor", null, null, null, "correo-invalido", true),
                CancellationToken.None));
    }

    [Fact]
    public async Task UpdateAsync_RejectsDuplicateDocument()
    {
        var repository = new FakeSellerRepository
        {
            Existing = CreateSeller(),
            DocumentInUse = true
        };
        var handler = new UpdateSellerHandler(new FakeClock(), new FakeCurrentUser(), repository);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            handler.ExecuteAsync(
                1,
                new SellerWriteRequest(1, "99999", "Vendedor", null, null, null, null, true),
                CancellationToken.None));
    }

    [Fact]
    public async Task SetActiveAsync_DeactivatesSeller()
    {
        var repository = new FakeSellerRepository();
        var handler = new SetSellerActiveHandler(new FakeClock(), new FakeCurrentUser(), repository);

        await handler.ExecuteAsync(5, false, CancellationToken.None);

        Assert.Equal(5, repository.LastActiveSellerId);
        Assert.False(repository.LastActiveValue);
    }

    private static SellerDetailsDto CreateSeller()
        => new(
            1,
            1,
            "12345",
            "Vendedor",
            null,
            null,
            null,
            null,
            true,
            new DateTime(2026, 1, 1),
            null);

    private sealed class FakeSellerRepository : ISellerRepository
    {
        public SellerWriteRequest? Created { get; private set; }
        public SellerDetailsDto? Existing { get; init; }
        public bool DocumentInUse { get; init; }
        public int? LastActiveSellerId { get; private set; }
        public bool LastActiveValue { get; private set; }

        public Task<IReadOnlyList<SellerRecordListItem>> ListAsync(
            string? term,
            bool? active,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<SellerDetailsDto?> GetByIdAsync(
            int idVendedor,
            CancellationToken cancellationToken)
            => Task.FromResult(Existing);

        public Task<SellerFormOptions> GetFormOptionsAsync(CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<int> CreateAsync(
            SellerWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            Created = request;
            return Task.FromResult(42);
        }

        public Task<bool> UpdateAsync(
            int idVendedor,
            SellerWriteRequest request,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<bool> SetActiveAsync(
            int idVendedor,
            bool active,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastActiveSellerId = idVendedor;
            LastActiveValue = active;
            return Task.FromResult(true);
        }

        public Task<bool> IsDocumentInUseAsync(
            int? excludeId,
            string document,
            CancellationToken cancellationToken)
            => Task.FromResult(DocumentInUse);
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
