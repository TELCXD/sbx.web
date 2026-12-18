using System.Data;
using Sbx.Application.Abstractions;
using Sbx.Application.Cash;
using Sbx.Application.Services;

namespace Sbx.UnitTests;

public class CashSessionServiceTests
{
    [Fact]
    public async Task CloseAsync_WithCashSale_SetsDifferenceToZero()
    {
        var repository = new FakeCashRepository(OpenSession(10_000m), Totals(cash: 5_000m));
        var service = CreateService(repository);

        await service.CloseAsync(new CloseCashCommand(1, 1, 15_000m), CancellationToken.None);

        Assert.Equal(0m, repository.LastDifference);
    }

    [Fact]
    public async Task CloseAsync_WithCashPayment_SubtractsFromExpectedCash()
    {
        var totals = new CashTotals(5_000m, 5_000m, 0m, 0m, 0m, 0m, 0m, 0m, 1_500m);
        var repository = new FakeCashRepository(OpenSession(10_000m), totals);
        var service = CreateService(repository);

        await service.CloseAsync(new CloseCashCommand(1, 1, 13_500m), CancellationToken.None);

        Assert.Equal(0m, repository.LastDifference);
    }

    [Fact]
    public async Task CloseAsync_WithNonCashSale_DoesNotIncludeItInExpectedCash()
    {
        var totals = new CashTotals(5_000m, 0m, 0m, 0m, 0m, 5_000m, 0m, 0m);
        var repository = new FakeCashRepository(OpenSession(10_000m), totals);
        var service = CreateService(repository);

        await service.CloseAsync(new CloseCashCommand(1, 1, 10_000m), CancellationToken.None);

        Assert.Equal(0m, repository.LastDifference);
    }

    [Fact]
    public async Task CloseAsync_WithSistecreditoSale_DoesNotIncludeItInExpectedCash()
    {
        var totals = new CashTotals(5_000m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 0m, 5_000m);
        var repository = new FakeCashRepository(OpenSession(10_000m), totals);
        var service = CreateService(repository);

        await service.CloseAsync(new CloseCashCommand(1, 1, 10_000m), CancellationToken.None);

        Assert.Equal(0m, repository.LastDifference);
    }

    [Fact]
    public async Task CloseAsync_WithShortFinalAmount_SetsNegativeDifference()
    {
        var repository = new FakeCashRepository(OpenSession(10_000m), Totals(cash: 5_000m));
        var service = CreateService(repository);

        await service.CloseAsync(new CloseCashCommand(1, 1, 14_500m), CancellationToken.None);

        Assert.Equal(-500m, repository.LastDifference);
    }

    [Fact]
    public async Task OpenAsync_UsesAuthenticatedUser()
    {
        var repository = new FakeCashRepository(null, Totals(cash: 0m));
        var service = CreateService(repository, new FakeCurrentUser(userId: 5));

        await service.OpenAsync(new OpenCashCommand(1, 999, 100m), CancellationToken.None);

        Assert.NotNull(repository.LastOpenCommand);
        Assert.Equal(5, repository.LastOpenCommand.IdUser);
    }

    [Fact]
    public async Task OpenAsync_WithoutPermission_ThrowsUnauthorized()
    {
        var repository = new FakeCashRepository(null, Totals(cash: 0m));
        var service = CreateService(repository, new FakeCurrentUser(isAdmin: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.OpenAsync(new OpenCashCommand(1, 1, 100m), CancellationToken.None));

        Assert.Null(repository.LastOpenCommand);
    }

    [Fact]
    public async Task GetTotalsAsync_WithoutPermission_ThrowsUnauthorized()
    {
        var repository = new FakeCashRepository(OpenSession(10_000m), Totals(cash: 5_000m));
        var service = CreateService(repository, new FakeCurrentUser(isAdmin: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.GetTotalsAsync(1, 7, CancellationToken.None));
    }

    [Fact]
    public async Task GetTotalsAsync_WithPermission_ReturnsTotals()
    {
        var repository = new FakeCashRepository(OpenSession(10_000m), Totals(cash: 5_000m));
        var service = CreateService(repository, new FakeCurrentUser(isAdmin: false, cajaTotales: true));

        var totals = await service.GetTotalsAsync(1, 7, CancellationToken.None);

        Assert.Equal(5_000m, totals.Cash);
    }

    [Fact]
    public async Task GetTotalsAsync_AsAdmin_ReturnsTotals()
    {
        var repository = new FakeCashRepository(OpenSession(10_000m), Totals(cash: 5_000m));
        var service = CreateService(repository, new FakeCurrentUser(isAdmin: true));

        var totals = await service.GetTotalsAsync(1, 7, CancellationToken.None);

        Assert.Equal(5_000m, totals.Cash);
    }

    private static CashSessionService CreateService(
        FakeCashRepository repository,
        ICurrentUser? currentUser = null)
        => new(new FakeDbSession(), new FakeClock(), currentUser ?? new FakeCurrentUser(), repository);

    private static CashSessionDto OpenSession(decimal initialAmount)
        => new(
            7,
            1,
            1,
            new DateTime(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc),
            initialAmount,
            null,
            null,
            "ABIERTA");

    private static CashTotals Totals(decimal cash)
        => new(5_000m, cash, 0m, 0m, 0m, 0m, 0m, 0m);

    private sealed class FakeCashRepository(CashSessionDto? open, CashTotals totals) : ICashRepository
    {
        public decimal? LastDifference { get; private set; }
        public OpenCashCommand? LastOpenCommand { get; private set; }

        public Task<CashSessionDto?> GetOpenAsync(int idTienda, int idUser, CancellationToken cancellationToken)
            => Task.FromResult(open);

        public Task<int> OpenAsync(OpenCashCommand command, CancellationToken cancellationToken)
        {
            LastOpenCommand = command;
            return Task.FromResult(7);
        }

        public Task CloseAsync(
            CloseCashCommand command,
            int sessionId,
            CashTotals totals,
            decimal difference,
            CancellationToken cancellationToken)
        {
            LastDifference = difference;
            return Task.CompletedTask;
        }

        public Task<CashTotals> GetTotalsAsync(int idTienda, int sessionId, CancellationToken cancellationToken)
            => Task.FromResult(totals);

        public Task<IReadOnlyList<CashSessionListItem>> ListAsync(
            int idTienda,
            int? idUser,
            int take,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task<CashSessionDetailDto?> GetByIdAsync(
            int idTienda,
            int sessionId,
            int? idUser,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();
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

    private sealed class FakeCurrentUser(int userId = 1, bool isAdmin = true, bool cajaTotales = false) : ICurrentUser
    {
        public int? UserId => userId;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin => isAdmin;

        public bool HasPermission(string menuUrl, string action)
            => isAdmin
               || (cajaTotales
                   && string.Equals(menuUrl, "caja-totales", StringComparison.OrdinalIgnoreCase)
                   && string.Equals(action, "read", StringComparison.OrdinalIgnoreCase));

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
