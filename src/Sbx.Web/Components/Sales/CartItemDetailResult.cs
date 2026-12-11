using Sbx.Application.Catalog;
using Sbx.Web.Components.Inventory;

namespace Sbx.Web.Components.Sales;

public sealed record CartItemDetailResult(
    ProductPresentationDto Presentation,
    LotSelection Lot);
