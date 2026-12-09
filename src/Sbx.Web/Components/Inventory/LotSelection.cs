using Sbx.Application.Catalog;

namespace Sbx.Web.Components.Inventory;

public sealed record LotSelection(
    string Label,
    ProductLotDto? Lot);
