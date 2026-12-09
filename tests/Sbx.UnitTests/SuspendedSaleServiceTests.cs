using System.Data;
using Sbx.Application.Abstractions;
using Sbx.Application.Sales;

namespace Sbx.UnitTests;

public class SuspendedSaleServiceTests
{
    [Fact]
    public async Task SuspendAsync_WithoutPermission_ThrowsUnauthorized()
    {
        var (service, repository, _) = CreateService(new FakeCurrentUser(isAdmin: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.SuspendAsync(null, ValidRequest(), CancellationToken.None));

        Assert.Null(repository.LastCreate);
    }

    [Fact]
    public async Task SuspendAsync_WithNoLines_Throws()
    {
        var (service, _, _) = CreateService();

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.SuspendAsync(
                null,
                ValidRequest() with { Lines = [] },
                CancellationToken.None));
    }

    [Fact]
    public async Task SuspendAsync_Valid_CreatesForAuthenticatedUser()
    {
        var user = new FakeCurrentUser(userId: 5, isAdmin: false);
        user.Permissions.Add("ventas:create");
        var (service, repository, _) = CreateService(user);

        var id = await service.SuspendAsync(null, ValidRequest(), CancellationToken.None);

        Assert.NotNull(repository.LastCreate);
        Assert.Equal(5, repository.LastCreateUser);
        Assert.Equal(5, id);
    }

    [Fact]
    public async Task SuspendAsync_WithExistingId_UpdatesSuspendedSale()
    {
        var repository = new FakeSuspendedSaleRepository { Sale = Sale() };
        var (service, _, _) = CreateService(repository: repository);

        var id = await service.SuspendAsync(9, ValidRequest(), CancellationToken.None);

        Assert.Equal(9, id);
        Assert.True(repository.UpdateCalled);
        Assert.Equal(9, repository.LastUpdateId);
        Assert.Null(repository.LastUpdateUserFilter);
    }

    [Fact]
    public async Task RecoverAsync_AsCashier_PassesUserFilter()
    {
        var user = new FakeCurrentUser(userId: 5, isAdmin: false);
        user.Permissions.Add("ventas:read");
        var repository = new FakeSuspendedSaleRepository { Sale = Sale() };
        var (service, _, _) = CreateService(user, repository);

        var sale = await service.RecoverAsync(1, 9, CancellationToken.None);

        Assert.Equal(9, sale.Id);
        Assert.Equal(5, repository.LastGetUserFilter);
    }

    [Fact]
    public async Task ListAsync_AsAdmin_DoesNotFilterByUser()
    {
        var repository = new FakeSuspendedSaleRepository();
        var (service, _, _) = CreateService(repository: repository);

        await service.ListAsync(1, 100, CancellationToken.None);

        Assert.Null(repository.LastListUser);
    }

    [Fact]
    public async Task CancelAsync_AsCashier_PassesUserFilterAndAuditUser()
    {
        var user = new FakeCurrentUser(userId: 5, isAdmin: false);
        user.Permissions.Add("ventas:create");
        var repository = new FakeSuspendedSaleRepository { Sale = Sale() };
        var (service, _, _) = CreateService(user, repository);

        await service.CancelAsync(1, 9, CancellationToken.None);

        Assert.Equal(5, repository.LastCancelUserFilter);
        Assert.Equal(5, repository.LastCancelUserAction);
    }

    private static (SuspendedSaleService Service, FakeSuspendedSaleRepository Repository, FakeDbSession Session) CreateService(
        ICurrentUser? currentUser = null,
        FakeSuspendedSaleRepository? repository = null)
    {
        repository ??= new FakeSuspendedSaleRepository();
        var session = new FakeDbSession();
        return (
            new SuspendedSaleService(session, repository, new FakeClock(), currentUser ?? new FakeCurrentUser()),
            repository,
            session);
    }

    private static SuspendedSaleWriteRequest ValidRequest()
        => new(
            1,
            4,
            1,
            1,
            null,
            [
                new SuspendedSaleLineInput(
                    1,
                    "SKU-1",
                    null,
                    "Producto",
                    2m,
                    null,
                    100m,
                    50m,
                    0m,
                    32m,
                    "IVA")
            ]);

    private static SuspendedSaleDto Sale()
        => new(
            9,
            1,
            4,
            "Consumidor final",
            1,
            "Vendedor",
            1,
            "Efectivo",
            null,
            null,
            "SUSPENDIDA",
            null,
            null,
            new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc),
            new DateTime(2026, 11, 30, 10, 0, 0, DateTimeKind.Utc),
            5,
            "cajero",
            232m,
            2m,
            [
                new SuspendedSaleLineDto(
                    1,
                    "SKU-1",
                    null,
                    "Producto",
                    2m,
                    null,
                    100m,
                    50m,
                    0m,
                    32m,
                    "IVA")
            ]);

    private sealed class FakeSuspendedSaleRepository : ISuspendedSaleRepository
    {
        public SuspendedSaleDto? Sale { get; set; }
        public SuspendedSaleWriteRequest? LastCreate { get; private set; }
        public int LastCreateUser { get; private set; }
        public bool UpdateCalled { get; private set; }
        public int LastUpdateId { get; private set; }
        public int? LastUpdateUserFilter { get; private set; }
        public int? LastGetUserFilter { get; private set; }
        public int? LastListUser { get; private set; }
        public int? LastCancelUserFilter { get; private set; }
        public int LastCancelUserAction { get; private set; }

        public Task<int> CreateAsync(
            int idTienda,
            int idUser,
            SuspendedSaleWriteRequest request,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastCreate = request;
            LastCreateUser = idUser;
            return Task.FromResult(5);
        }

        public Task<bool> UpdateAsync(
            int idTienda,
            int idVentaSuspendida,
            int? idUser,
            int idUserAction,
            SuspendedSaleWriteRequest request,
            DateTime now,
            CancellationToken cancellationToken)
        {
            UpdateCalled = true;
            LastUpdateId = idVentaSuspendida;
            LastUpdateUserFilter = idUser;
            return Task.FromResult(true);
        }

        public Task<SuspendedSaleDto?> GetByIdAsync(
            int idTienda,
            int idVentaSuspendida,
            int? idUser,
            CancellationToken cancellationToken)
        {
            LastGetUserFilter = idUser;
            return Task.FromResult(Sale);
        }

        public Task<IReadOnlyList<SuspendedSaleListItem>> ListAsync(
            int idTienda,
            int? idUser,
            int take,
            CancellationToken cancellationToken)
        {
            LastListUser = idUser;
            return Task.FromResult<IReadOnlyList<SuspendedSaleListItem>>([]);
        }

        public Task<int> CountAsync(
            int idTienda,
            int? idUser,
            CancellationToken cancellationToken)
            => Task.FromResult(0);

        public Task<bool> MarkInvoicedAsync(
            int idTienda,
            int idVentaSuspendida,
            int idVenta,
            int? idUser,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<bool> CancelAsync(
            int idTienda,
            int idVentaSuspendida,
            int? idUser,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastCancelUserFilter = idUser;
            LastCancelUserAction = idUserAction;
            return Task.FromResult(true);
        }
    }

    private sealed class FakeDbSession : IDbSession
    {
        public IDbConnection Connection => throw new NotSupportedException();
        public IDbTransaction? Transaction { get; private set; }
        public bool HasActiveTransaction => Transaction is not null;
        public int? TenantId => 1;
        public int? IdTienda => 1;

        public Task OpenAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public Task BeginTransactionAsync(CancellationToken cancellationToken)
        {
            Transaction = new FakeTransaction();
            return Task.CompletedTask;
        }

        public Task CommitAsync(CancellationToken cancellationToken)
        {
            Transaction = null;
            return Task.CompletedTask;
        }

        public Task RollbackAsync(CancellationToken cancellationToken)
        {
            Transaction = null;
            return Task.CompletedTask;
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    private sealed class FakeTransaction : IDbTransaction
    {
        public IDbConnection? Connection => null;
        public IsolationLevel IsolationLevel => IsolationLevel.Unspecified;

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
