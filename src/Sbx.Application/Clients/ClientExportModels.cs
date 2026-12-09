using Sbx.Application.Tenancy;

namespace Sbx.Application.Clients;

public sealed record ClientExportFilter(string Label, string Value);

public sealed record ClientExportModel(
    IReadOnlyList<ClientRecordListItem> Clients,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<ClientExportFilter> Filters);
