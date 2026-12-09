using Sbx.Application.Tenancy;

namespace Sbx.Application.Inventory;

public sealed record InventoryExportFilter(string Label, string Value);

public sealed record InventoryStockExportModel(
    InventoryStockSummaryResult Summary,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<InventoryExportFilter> Filters);

public sealed record InventoryMovementExportModel(
    IReadOnlyList<InventoryMovementListItem> Movements,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<InventoryExportFilter> Filters);

public sealed record InventoryAlertExportModel(
    InventoryAlertResult Result,
    TiendaDetailsDto? Tienda,
    IReadOnlyList<InventoryExportFilter> Filters);
