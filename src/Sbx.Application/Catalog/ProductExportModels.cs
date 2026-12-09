using Sbx.Application.Tenancy;

namespace Sbx.Application.Catalog;

public sealed record ProductExportFilter(string Label, string Value);

public sealed record ProductExportModel(
    IReadOnlyList<ProductListItem> Products,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<ProductExportFilter> Filters);
