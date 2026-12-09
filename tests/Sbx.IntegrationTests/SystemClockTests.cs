using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Domain.Configuration;
using Sbx.Infrastructure.Time;

namespace Sbx.IntegrationTests;

public class SystemClockTests
{
    [Fact]
    public async Task NowAsync_UsesConfiguredTimeZone()
    {
        var before = DateTime.UtcNow.AddHours(-5).AddSeconds(-2);
        var now = await CreateClock(BusinessTimeZone.DefaultId).NowAsync(CancellationToken.None);
        var after = DateTime.UtcNow.AddHours(-5).AddSeconds(2);

        Assert.InRange(now, before, after);
    }

    [Fact]
    public async Task TodayAsync_UsesConfiguredTimeZone()
    {
        var clock = CreateClock("SA Pacific Standard Time");

        var now = await clock.NowAsync(CancellationToken.None);
        var today = await clock.TodayAsync(CancellationToken.None);

        Assert.Equal(DateOnly.FromDateTime(now), today);
    }

    [Fact]
    public async Task NowAsync_WithMissingParameter_UsesBogota()
    {
        var before = DateTime.UtcNow.AddHours(-5).AddSeconds(-2);
        var now = await CreateClock(null).NowAsync(CancellationToken.None);
        var after = DateTime.UtcNow.AddHours(-5).AddSeconds(2);

        Assert.InRange(now, before, after);
    }

    [Fact]
    public async Task NowAsync_UsesUpdatedParameterWithoutRestart()
    {
        var repository = new FakeParametroRepository(BusinessTimeZone.DefaultId);
        var clock = new SystemClock(repository);

        var bogota = await clock.NowAsync(CancellationToken.None);
        repository.Value = "UTC";
        var utc = await clock.NowAsync(CancellationToken.None);

        Assert.InRange(utc - bogota, TimeSpan.FromHours(4.99), TimeSpan.FromHours(5.01));
    }

    private static SystemClock CreateClock(string? value)
        => new(new FakeParametroRepository(value));

    private sealed class FakeParametroRepository(string? value) : IParametroRepository
    {
        public string? Value { get; set; } = value;

        public Task<string?> GetValueAsync(string nombre, CancellationToken cancellationToken)
            => Task.FromResult(Value);

        public Task<IReadOnlyList<Parametro>> ListAsync(CancellationToken cancellationToken)
            => Task.FromResult<IReadOnlyList<Parametro>>([]);

        public Task<bool> ExistsAsync(string nombre, int? exceptId, CancellationToken cancellationToken)
            => Task.FromResult(false);

        public Task<int> CreateAsync(ParametroWriteRequest request, CancellationToken cancellationToken)
            => Task.FromResult(1);

        public Task<bool> UpdateAsync(int id, ParametroWriteRequest request, CancellationToken cancellationToken)
            => Task.FromResult(true);

        public Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
            => Task.FromResult(true);
    }
}
