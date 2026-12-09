using Sbx.Application.Tenancy;

namespace Sbx.Application.Sales;

public sealed record SaleHistoryExportFilter(string Label, string Value);

public sealed record SaleHistoryExportModel(
    IReadOnlyList<SaleListItem> Sales,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<SaleHistoryExportFilter> Filters);

public sealed record SaleHistoryDetailDto(
    int IdVenta,
    string Number,
    DateTime CreationDate,
    string ClientName,
    string SellerName,
    string UserActionName,
    string PaymentMethodName,
    string Estado,
    decimal Total,
    IReadOnlyList<SaleDetailLineDto> Lines);

public sealed record SaleHistoryDetailExportModel(
    IReadOnlyList<SaleHistoryDetailDto> Sales,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<SaleHistoryExportFilter> Filters);
