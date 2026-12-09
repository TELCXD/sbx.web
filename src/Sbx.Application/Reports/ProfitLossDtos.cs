using Sbx.Application.Tenancy;

namespace Sbx.Application.Reports;

public sealed record ProfitLossFilter(
    DateTime From,
    DateTime To);

public sealed record ProfitLossSummary(
    int SaleCount,
    decimal TotalBilled,
    decimal NetSales,
    decimal Tax,
    decimal Cost,
    decimal GrossProfit,
    decimal Expenses,
    decimal NetProfit,
    decimal GrossMargin,
    decimal NetMargin);

public sealed record ProfitLossResult(
    ProfitLossSummary Summary,
    SalesReportResult Sales,
    GastoReportResult Expenses);

public sealed record ProfitLossExportFilter(string Label, string Value);

public sealed record ProfitLossExportModel(
    ProfitLossResult Result,
    ProfitLossFilter Filter,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<ProfitLossExportFilter> Filters);
