using Sbx.Application.Abstractions;
using Sbx.Application.Reports;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Services;

public interface ISalesReportQueries
{
    Task<SalesReportResult> GetAsync(
        int idTienda,
        SalesReportFilter filter,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SalesReportUserOption>> GetUsersAsync(
        CancellationToken cancellationToken);
}

public sealed class SalesReportQueries(
    ISalesReportRepository repository,
    ICurrentUser currentUser) : ISalesReportQueries
{
    public async Task<SalesReportResult> GetAsync(
        int idTienda,
        SalesReportFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        PermissionGuard.Ensure(currentUser, "reportes", "read");
        var tenantId = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        if (filter.From == default || filter.To == default)
        {
            throw new ArgumentException("El rango de fechas es obligatorio.", nameof(filter));
        }

        var from = filter.From.Date;
        var to = filter.To.Date;
        if (from > to)
        {
            throw new ArgumentException(
                "La fecha inicial no puede ser posterior a la fecha final.",
                nameof(filter));
        }

        if ((to - from).TotalDays > 1830)
        {
            throw new ArgumentException(
                "El rango de fechas no puede superar 5 años.",
                nameof(filter));
        }

        var estado = string.IsNullOrWhiteSpace(filter.Estado)
            || string.Equals(filter.Estado, "TODAS", StringComparison.OrdinalIgnoreCase)
                ? null
                : filter.Estado.Trim().ToUpperInvariant();

        var normalized = filter with
        {
            From = from,
            To = to,
            Estado = estado
        };

        var effectiveUser = currentUser.IsAdmin
            ? normalized.IdUsuario
            : currentUser.UserId;
        var result = await repository.GetAsync(
            tenantId,
            idTienda,
            effectiveUser,
            normalized,
            cancellationToken);

        var summary = result.Summary with
        {
            Balance = result.Summary.Total - result.Summary.Paid,
            AverageTicket = result.Summary.SaleCount > 0
                ? decimal.Round(
                    result.Summary.Total / result.Summary.SaleCount,
                    2,
                    MidpointRounding.AwayFromZero)
                : 0m,
            EstimatedProfit = result.Summary.Subtotal - result.Summary.Cost
        };

        return result with
        {
            Summary = summary,
            Trend = FillMissingPeriods(normalized, result.Trend),
            BySeller = WithParticipation(result.BySeller),
            ByPaymentMethod = WithParticipation(result.ByPaymentMethod),
            TopProducts = WithParticipation(result.TopProducts),
            ByUser = WithParticipation(result.ByUser)
        };
    }

    public Task<IReadOnlyList<SalesReportUserOption>> GetUsersAsync(
        CancellationToken cancellationToken)
    {
        PermissionGuard.Ensure(currentUser, "reportes", "read");
        var tenantId = TenantScope.GetTenantId(currentUser);
        return repository.GetUsersAsync(tenantId, cancellationToken);
    }

    private static IReadOnlyList<SalesReportTrendPoint> FillMissingPeriods(
        SalesReportFilter filter,
        IReadOnlyList<SalesReportTrendPoint> points)
    {
        var byPeriod = points
            .GroupBy(point => point.Period)
            .ToDictionary(
                group => group.Key,
                group => new SalesReportTrendPoint(
                    group.Key,
                    group.Sum(point => point.Total),
                    group.Sum(point => point.SaleCount)));

        var from = DateOnly.FromDateTime(filter.From);
        var to = DateOnly.FromDateTime(filter.To);
        var periods = new List<DateOnly>();

        switch (filter.GroupBy)
        {
            case SalesReportGroupBy.Week:
                for (var period = StartOfWeek(from); period <= to; period = period.AddDays(7))
                {
                    periods.Add(period);
                }

                break;
            case SalesReportGroupBy.Month:
                for (var period = new DateOnly(from.Year, from.Month, 1);
                     period <= to;
                     period = period.AddMonths(1))
                {
                    periods.Add(period);
                }

                break;
            default:
                for (var period = from; period <= to; period = period.AddDays(1))
                {
                    periods.Add(period);
                }

                break;
        }

        return periods
            .Select(period => byPeriod.TryGetValue(period, out var point)
                ? point
                : new SalesReportTrendPoint(period, 0m, 0))
            .ToList();
    }

    private static DateOnly StartOfWeek(DateOnly date)
    {
        var offset = ((int)date.DayOfWeek + 6) % 7;
        return date.AddDays(-offset);
    }

    private static IReadOnlyList<SalesReportGroupItem> WithParticipation(
        IReadOnlyList<SalesReportGroupItem> items)
    {
        var total = items.Sum(item => item.Total);
        if (total <= 0m)
        {
            return items;
        }

        return items
            .Select(item => item with
            {
                Participation = decimal.Round(
                    item.Total / total * 100m,
                    2,
                    MidpointRounding.AwayFromZero)
            })
            .ToList();
    }
}
