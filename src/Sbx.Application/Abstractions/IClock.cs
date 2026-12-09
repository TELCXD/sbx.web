namespace Sbx.Application.Abstractions;

public interface IClock
{
    Task<DateTime> NowAsync(CancellationToken cancellationToken = default);
    Task<DateOnly> TodayAsync(CancellationToken cancellationToken = default);
}
