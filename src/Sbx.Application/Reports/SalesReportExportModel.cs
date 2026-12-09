using Sbx.Application.Tenancy;

namespace Sbx.Application.Reports;

public sealed record SalesReportExportFilter(string Label, string Value);

public sealed record SalesReportExportModel(
    SalesReportResult Report,
    SalesReportFilter Filter,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<SalesReportExportFilter> Filters);
