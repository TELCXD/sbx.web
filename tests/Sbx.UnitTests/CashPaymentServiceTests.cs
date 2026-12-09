using System.Data;
using Sbx.Application.Abstractions;
using Sbx.Application.Cash;

namespace Sbx.UnitTests;

public class CashPaymentServiceTests
{
    [Fact]
    public async Task CreateAsync_WithoutOpenSession_Throws()
    {
        var payments = new FakeCashPaymentRepository();
        var service = CreateService(new FakeCashRepository(null, Totals()), payments);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.CreateAsync(ValidCommand(), CancellationToken.None));

        Assert.Null(payments.LastCreate);
    }

    [Fact]
    public async Task CreateAsync_WithZeroAmount_Throws()
    {
        var payments = new FakeCashPaymentRepository();
        var service = CreateService(OpenCashRepository(), payments);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(ValidCommand() with { Amount = 0m }, CancellationToken.None));

        Assert.Null(payments.LastCreate);
    }

    [Fact]
    public async Task CreateAsync_SupplierPaymentWithoutSupplier_Throws()
    {
        var payments = new FakeCashPaymentRepository();
        var service = CreateService(OpenCashRepository(), payments);

        await Assert.ThrowsAsync<ArgumentException>(() =>
            service.CreateAsync(
                ValidCommand() with
                {
                    Category = CashPaymentCategories.SupplierPayment,
                    IdProveedor = null
                },
                CancellationToken.None));

        Assert.Null(payments.LastCreate);
    }

    [Fact]
    public async Task CreateAsync_Valid_UsesOpenSessionAndAuthenticatedUser()
    {
        var payments = new FakeCashPaymentRepository
        {
            Payment = Payment(state: "REGISTRADO")
        };
        var service = CreateService(OpenCashRepository(), payments, new FakeCurrentUser(userId: 5));

        await service.CreateAsync(ValidCommand(), CancellationToken.None);

        Assert.NotNull(payments.LastCreate);
        Assert.Equal(7, payments.LastSessionId);
        Assert.Equal(5, payments.LastUserId);
        Assert.Equal("Pago de prueba", payments.LastCreate.Description);
    }

    [Fact]
    public async Task CreateAsync_WithoutPermission_ThrowsUnauthorized()
    {
        var payments = new FakeCashPaymentRepository();
        var service = CreateService(
            OpenCashRepository(),
            payments,
            new FakeCurrentUser(isAdmin: false));

        await Assert.ThrowsAsync<UnauthorizedAccessException>(() =>
            service.CreateAsync(ValidCommand(), CancellationToken.None));

        Assert.Null(payments.LastCreate);
    }

    [Fact]
    public async Task VoidAsync_WhenRepositoryCannotVoid_Throws()
    {
        var payments = new FakeCashPaymentRepository
        {
            Payment = Payment(state: "REGISTRADO"),
            VoidResult = false
        };
        var service = CreateService(OpenCashRepository(), payments);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.VoidAsync(new VoidCashPaymentCommand(1, 9, "Error"), CancellationToken.None));
    }

    [Fact]
    public async Task VoidAsync_FromAnotherSession_Throws()
    {
        var payments = new FakeCashPaymentRepository
        {
            Payment = Payment(state: "REGISTRADO") with { SessionId = 8 }
        };
        var service = CreateService(OpenCashRepository(), payments);

        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            service.VoidAsync(new VoidCashPaymentCommand(1, 9, null), CancellationToken.None));

        Assert.False(payments.VoidCalled);
    }

    [Fact]
    public async Task VoidAsync_Valid_PassesReasonAndAuthenticatedUser()
    {
        var payments = new FakeCashPaymentRepository
        {
            Payment = Payment(state: "REGISTRADO")
        };
        var service = CreateService(OpenCashRepository(), payments, new FakeCurrentUser(userId: 5));

        await service.VoidAsync(new VoidCashPaymentCommand(1, 9, "Pago duplicado"), CancellationToken.None);

        Assert.True(payments.VoidCalled);
        Assert.Equal(5, payments.LastVoidUser);
        Assert.Equal("Pago duplicado", payments.LastVoidReason);
    }

    [Fact]
    public async Task ListAsync_AsCashier_FiltersByAuthenticatedUser()
    {
        var payments = new FakeCashPaymentRepository();
        var service = CreateService(
            OpenCashRepository(),
            payments,
            new FakeCurrentUser(userId: 5, isAdmin: false, cajaRead: true));

        await service.ListAsync(
            1,
            new CashPaymentFilter(null, null, null, null, null, null, null, 100),
            CancellationToken.None);

        Assert.Equal(5, payments.LastListUserId);
    }

    [Fact]
    public async Task ListAsync_AsAdmin_DoesNotFilterByUser()
    {
        var payments = new FakeCashPaymentRepository();
        var service = CreateService(
            OpenCashRepository(),
            payments,
            new FakeCurrentUser(userId: 5, isAdmin: true));

        await service.ListAsync(
            1,
            new CashPaymentFilter(null, null, null, null, null, null, null, 100),
            CancellationToken.None);

        Assert.Null(payments.LastListUserId);
    }

    [Fact]
    public async Task ListBySessionAsync_AsCashier_FiltersByAuthenticatedUser()
    {
        var payments = new FakeCashPaymentRepository();
        var service = CreateService(
            OpenCashRepository(),
            payments,
            new FakeCurrentUser(userId: 5, isAdmin: false, cajaRead: true));

        await service.ListBySessionAsync(1, 7, CancellationToken.None);

        Assert.Equal(5, payments.LastSessionUserId);
    }

    [Fact]
    public async Task GetAvailabilityAsync_SubtractsCashOutFromExpectedCash()
    {
        var service = CreateService(
            new FakeCashRepository(
                OpenSession(10_000m),
                new CashTotals(5_000m, 5_000m, 0m, 0m, 0m, 0m, 0m, 0m, 2_000m)),
            new FakeCashPaymentRepository());

        var availability = await service.GetAvailabilityAsync(1, CancellationToken.None);

        Assert.NotNull(availability);
        Assert.Equal(13_000m, availability.ExpectedCash);
        Assert.Equal(2_000m, availability.CashOut);
    }

    private static CashPaymentService CreateService(
        FakeCashRepository cashRepository,
        FakeCashPaymentRepository paymentRepository,
        ICurrentUser? currentUser = null)
        => new(cashRepository, paymentRepository, new FakeClock(), currentUser ?? new FakeCurrentUser());

    private static FakeCashRepository OpenCashRepository()
        => new(OpenSession(10_000m), Totals());

    private static CreateCashPaymentCommand ValidCommand()
        => new(
            1,
            1_500m,
            "  Pago de prueba  ",
            CashPaymentCategories.OperationalExpense,
            null,
            "REC-001");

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

    private static CashTotals Totals()
        => new(5_000m, 2_000m, 0m, 0m, 0m, 0m, 0m, 0m);

    private static CashPaymentDto Payment(string state)
        => new(
            9,
            1,
            null,
            null,
            7,
            1_500m,
            "Pago de prueba",
            CashPaymentCategories.OperationalExpense,
            "REC-001",
            state,
            new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc),
            5,
            "admin",
            null,
            null,
            null,
            null,
            "ABIERTA",
            new DateTime(2026, 11, 30, 8, 0, 0, DateTimeKind.Utc));

    private sealed class FakeCashRepository(CashSessionDto? open, CashTotals totals) : ICashRepository
    {
        public Task<CashSessionDto?> GetOpenAsync(int idTienda, int idUser, CancellationToken cancellationToken)
            => Task.FromResult(open);

        public Task<CashTotals> GetTotalsAsync(int idTienda, int sessionId, CancellationToken cancellationToken)
            => Task.FromResult(totals);

        public Task<int> OpenAsync(OpenCashCommand command, CancellationToken cancellationToken)
            => throw new NotSupportedException();

        public Task CloseAsync(
            CloseCashCommand command,
            int sessionId,
            CashTotals totals,
            decimal difference,
            CancellationToken cancellationToken)
            => throw new NotSupportedException();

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

    private sealed class FakeCashPaymentRepository : ICashPaymentRepository
    {
        public CreateCashPaymentCommand? LastCreate { get; private set; }
        public int LastSessionId { get; private set; }
        public int LastUserId { get; private set; }
        public bool VoidCalled { get; private set; }
        public int LastVoidUser { get; private set; }
        public string? LastVoidReason { get; private set; }
        public int? LastListUserId { get; private set; }
        public int? LastSessionUserId { get; private set; }
        public CashPaymentDto? Payment { get; set; }
        public bool VoidResult { get; set; } = true;

        public Task<int> CreateAsync(
            int idTienda,
            int sessionId,
            int idUser,
            CreateCashPaymentCommand command,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastCreate = command;
            LastSessionId = sessionId;
            LastUserId = idUser;
            return Task.FromResult(Payment?.Id ?? 9);
        }

        public Task<CashPaymentDto?> GetByIdAsync(
            int idTienda,
            int paymentId,
            CancellationToken cancellationToken)
            => Task.FromResult(Payment);

        public Task<bool> VoidAsync(
            int idTienda,
            int paymentId,
            int idUser,
            string? reason,
            DateTime now,
            CancellationToken cancellationToken)
        {
            VoidCalled = true;
            LastVoidUser = idUser;
            LastVoidReason = reason;
            return Task.FromResult(VoidResult);
        }

        public Task<IReadOnlyList<CashPaymentDto>> ListBySessionAsync(
            int idTienda,
            int? idUser,
            int sessionId,
            CancellationToken cancellationToken)
        {
            LastSessionUserId = idUser;
            return Task.FromResult<IReadOnlyList<CashPaymentDto>>([]);
        }

        public Task<IReadOnlyList<CashPaymentDto>> ListAsync(
            int idTienda,
            int? idUser,
            CashPaymentFilter filter,
            CancellationToken cancellationToken)
        {
            LastListUserId = idUser;
            return Task.FromResult<IReadOnlyList<CashPaymentDto>>([]);
        }

        public Task<IReadOnlyList<SupplierLookupItem>> SearchSuppliersAsync(
            string? term,
            int take,
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<SupplierLookupItem>>([]);
    }

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateTime(2026, 11, 30, 12, 0, 0, DateTimeKind.Utc));

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateOnly(2026, 11, 30));
    }

    private sealed class FakeCurrentUser(int userId = 1, bool isAdmin = true, bool cajaRead = false) : ICurrentUser
    {
        public int? UserId => userId;
        public int? TenantId => 1;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin => isAdmin;

        public bool HasPermission(string menuUrl, string action)
            => isAdmin || (cajaRead && menuUrl == "caja" && action == "read");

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
