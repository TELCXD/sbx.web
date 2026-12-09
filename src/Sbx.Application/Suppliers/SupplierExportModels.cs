using Sbx.Application.Tenancy;

namespace Sbx.Application.Suppliers;

public sealed record SupplierExportFilter(string Label, string Value);

public sealed record SupplierExportModel(
    IReadOnlyList<SupplierRecordListItem> Suppliers,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<SupplierExportFilter> Filters);
