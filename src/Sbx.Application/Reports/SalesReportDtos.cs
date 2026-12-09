namespace Sbx.Application.Reports;

public enum SalesReportGroupBy
{
    Day,
    Week,
    Month
}

public sealed record SalesReportFilter(
    DateTime From,
    DateTime To,
    int? IdVendedor = null,
    int? IdCliente = null,
    int? IdMetodoPago = null,
    int? IdProducto = null,
    string? Estado = "FACTURADA",
    SalesReportGroupBy GroupBy = SalesReportGroupBy.Day,
    int? IdUsuario = null);

public sealed record SalesReportUserOption(
    int Id,
    string UserName);

public sealed record SalesReportSummary(
    int SaleCount,
    decimal Total,
    decimal Subtotal,
    decimal Tax,
    decimal Paid,
    decimal Balance,
    decimal AverageTicket,
    decimal Items,
    decimal Cost,
    decimal EstimatedProfit);

public sealed record SalesReportTrendPoint(
    DateOnly Period,
    decimal Total,
    int SaleCount);

public sealed record SalesReportGroupItem(
    string Key,
    string Label,
    decimal Total,
    int SaleCount,
    decimal Quantity,
    decimal Participation);

public sealed record SalesReportResult(
    SalesReportSummary Summary,
    IReadOnlyList<SalesReportTrendPoint> Trend,
    IReadOnlyList<SalesReportGroupItem> BySeller,
    IReadOnlyList<SalesReportGroupItem> ByPaymentMethod,
    IReadOnlyList<SalesReportGroupItem> TopProducts,
    IReadOnlyList<SalesReportGroupItem> ByUser);
