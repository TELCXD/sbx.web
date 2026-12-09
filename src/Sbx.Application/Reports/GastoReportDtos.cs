using Sbx.Application.Gastos;
using Sbx.Application.Tenancy;

namespace Sbx.Application.Reports;

public sealed record GastoReportFilter(
    DateTime From,
    DateTime To,
    int? IdCategoriaGasto = null,
    int? IdSubcategoriaGasto = null,
    int? IdProveedor = null,
    string? Estado = "REGISTRADO",
    string? Term = null);

public sealed record GastoReportLookupOption(
    int Id,
    string Name);

public sealed record GastoReportSupplierOption(
    int Id,
    string Document,
    string Name);

public sealed record GastoReportSummary(
    int Count,
    decimal Total,
    decimal Average,
    decimal VoidedTotal);

public sealed record GastoReportGroupItem(
    string Label,
    int Count,
    decimal Total,
    decimal Participation);

public sealed record GastoReportPeriodItem(
    DateOnly Period,
    int Count,
    decimal Total);

public sealed record GastoReportDetailItem(
    string Category,
    string Subcategory,
    string Detail,
    int Count,
    decimal Total,
    decimal Participation);

public sealed record GastoReportResult(
    GastoReportSummary Summary,
    IReadOnlyList<GastoReportGroupItem> ByCategory,
    IReadOnlyList<GastoReportGroupItem> BySubcategory,
    IReadOnlyList<GastoReportDetailItem> ByDetail,
    IReadOnlyList<GastoReportGroupItem> BySupplier,
    IReadOnlyList<GastoReportPeriodItem> ByMonth,
    IReadOnlyList<GastoDto> Details);

public sealed record GastoReportExportFilter(string Label, string Value);

public sealed record GastoReportExportModel(
    GastoReportResult Result,
    GastoReportFilter Filter,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<GastoReportExportFilter> Filters);
