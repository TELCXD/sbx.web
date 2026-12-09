using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;

namespace Sbx.Infrastructure.Time;

public sealed class SystemClock(IParametroRepository parameters) : IClock
{
    public async Task<DateTime> NowAsync(CancellationToken cancellationToken = default)
        => TimeZoneInfo.ConvertTime(DateTime.UtcNow, await GetTimeZoneAsync(cancellationToken));

    public async Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default)
        => DateOnly.FromDateTime(await NowAsync(cancellationToken));

    private async Task<TimeZoneInfo> GetTimeZoneAsync(CancellationToken cancellationToken)
    {
        var value = await parameters.GetValueAsync(BusinessTimeZone.ParameterName, cancellationToken);
        return BusinessTimeZone.Resolve(value);
    }
}
