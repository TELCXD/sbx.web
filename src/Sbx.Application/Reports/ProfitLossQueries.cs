using Sbx.Application.Abstractions;
using Sbx.Application.Services;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Reports;

public interface IProfitLossQueries
{
    Task<ProfitLossResult> GetAsync(
        int idTienda,
        ProfitLossFilter filter,
        CancellationToken cancellationToken);
}

public sealed class ProfitLossQueries(
    ISalesReportQueries salesQueries,
    IGastoReportQueries expenseQueries,
    ICurrentUser currentUser) : IProfitLossQueries
{
    public async Task<ProfitLossResult> GetAsync(
        int idTienda,
        ProfitLossFilter filter,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(filter);
        PermissionGuard.Ensure(currentUser, "reportes", "read");
        _ = TenantScope.GetTenantId(currentUser);
        TenantScope.EnsureStore(idTienda, currentUser.IdTienda);

        var from = filter.From.Date;
        var to = filter.To.Date;
        if (from == default || to == default)
        {
            throw new ArgumentException("El rango de fechas es obligatorio.", nameof(filter));
        }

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

        var salesFilter = new SalesReportFilter(
            from,
            to,
            Estado: "FACTURADA",
            GroupBy: SalesReportGroupBy.Month,
            IdUsuario: currentUser.IsAdmin ? null : currentUser.UserId);
        var expenseFilter = new GastoReportFilter(
            from,
            to,
            Estado: "REGISTRADO");

        var sales = await salesQueries.GetAsync(idTienda, salesFilter, cancellationToken);
        var expenses = await expenseQueries.GetAsync(idTienda, expenseFilter, cancellationToken);

        var netSales = sales.Summary.Subtotal;
        var cost = sales.Summary.Cost;
        var grossProfit = decimal.Round(netSales - cost, 2, MidpointRounding.AwayFromZero);
        var expensesTotal = expenses.Summary.Total;
        var netProfit = decimal.Round(grossProfit - expensesTotal, 2, MidpointRounding.AwayFromZero);

        return new ProfitLossResult(
            new ProfitLossSummary(
                sales.Summary.SaleCount,
                sales.Summary.Total,
                netSales,
                sales.Summary.Tax,
                cost,
                grossProfit,
                expensesTotal,
                netProfit,
                netSales > 0m
                    ? decimal.Round(grossProfit / netSales * 100m, 2, MidpointRounding.AwayFromZero)
                    : 0m,
                netSales > 0m
                    ? decimal.Round(netProfit / netSales * 100m, 2, MidpointRounding.AwayFromZero)
                    : 0m),
            sales,
            expenses);
    }
}
