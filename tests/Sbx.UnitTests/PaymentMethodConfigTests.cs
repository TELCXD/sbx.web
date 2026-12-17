using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;

namespace Sbx.UnitTests;

public class PaymentMethodConfigTests
{
    [Fact]
    public async Task SetPaymentMethodActiveAsync_DisablesWhenAnotherRemains()
    {
        var repository = new FakePaymentMethodConfigRepository(
        [
            new PaymentMethodSettingItem(1, "EF", "Efectivo", true, false, true),
            new PaymentMethodSettingItem(2, "NQ", "Nequi", false, true, true)
        ]);
        var commands = CreateCommands(repository);

        await commands.SetPaymentMethodActiveAsync(2, false, CancellationToken.None);

        Assert.False(repository.Items.Single(item => item.IdMetodoPago == 2).Active);
        Assert.Equal(2, repository.LastUpdatedId);
        Assert.False(repository.LastActive);
        Assert.Equal(5, repository.LastUserId);
    }

    [Fact]
    public async Task SetPaymentMethodActiveAsync_RejectsDisablingLastActive()
    {
        var repository = new FakePaymentMethodConfigRepository(
        [
            new PaymentMethodSettingItem(1, "EF", "Efectivo", true, false, true),
            new PaymentMethodSettingItem(2, "NQ", "Nequi", false, true, false)
        ]);
        var commands = CreateCommands(repository);

        var error = await Assert.ThrowsAsync<InvalidOperationException>(
            () => commands.SetPaymentMethodActiveAsync(1, false, CancellationToken.None));

        Assert.Contains("al menos un método de pago activo", error.Message);
        Assert.Null(repository.LastUpdatedId);
        Assert.True(repository.Items.Single(item => item.IdMetodoPago == 1).Active);
    }

    [Fact]
    public async Task SetPaymentMethodActiveAsync_EnablesInactiveMethod()
    {
        var repository = new FakePaymentMethodConfigRepository(
        [
            new PaymentMethodSettingItem(1, "EF", "Efectivo", true, false, true),
            new PaymentMethodSettingItem(2, "NQ", "Nequi", false, true, false)
        ]);
        var commands = CreateCommands(repository);

        await commands.SetPaymentMethodActiveAsync(2, true, CancellationToken.None);

        Assert.True(repository.Items.Single(item => item.IdMetodoPago == 2).Active);
        Assert.Equal(2, repository.LastUpdatedId);
        Assert.True(repository.LastActive);
    }

    private static ConfigurationCommands CreateCommands(IPaymentMethodConfigRepository repository)
        => new(
            null!,
            null!,
            null!,
            null!,
            null!,
            null!,
            repository,
            null!,
            null!,
            new FakeClock(),
            new FakeCurrentUser());

    private sealed class FakeClock : IClock
    {
        public Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateTime(2026, 12, 16, 12, 0, 0, DateTimeKind.Utc));

        public Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(new DateOnly(2026, 12, 16));
    }

    private sealed class FakeCurrentUser : ICurrentUser
    {
        public int? UserId => 5;
        public int? TenantId => 7;
        public string UserName => "admin";
        public int? IdTienda => 1;
        public bool IsAdmin => true;

        public bool HasPermission(string menuUrl, string action)
            => menuUrl == "configuracion" && action == "update";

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

    private sealed class FakePaymentMethodConfigRepository(
        IReadOnlyList<PaymentMethodSettingItem> items) : IPaymentMethodConfigRepository
    {
        public List<PaymentMethodSettingItem> Items { get; } = items.ToList();
        public int? LastUpdatedId { get; private set; }
        public bool? LastActive { get; private set; }
        public int? LastUserId { get; private set; }

        public Task<IReadOnlyList<PaymentMethodSettingItem>> ListAsync(
            CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<PaymentMethodSettingItem>>(Items.ToList());

        public Task<bool> SetActiveAsync(
            int idMetodoPago,
            bool active,
            int idUserAction,
            DateTime now,
            CancellationToken cancellationToken)
        {
            LastUpdatedId = idMetodoPago;
            LastActive = active;
            LastUserId = idUserAction;
            var index = Items.FindIndex(item => item.IdMetodoPago == idMetodoPago);
            if (index < 0)
            {
                return Task.FromResult(false);
            }

            Items[index] = Items[index] with { Active = active };
            return Task.FromResult(true);
        }
    }
}
