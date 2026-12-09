namespace Sbx.Application.Quotations;

public sealed record QuotationLineInput(
    int IdProducto,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountAmount,
    int? IdPresentacion = null,
    string? Barcode = null,
    bool ApplyPromotion = true,
    int? IdPromocion = null,
    string? PromotionName = null,
    string? PromotionType = null,
    decimal? PromotionValue = null,
    DateOnly? PromotionEndDate = null);

public sealed record CreateQuotationCommand(
    int IdTienda,
    int? IdCliente,
    int? IdVendedor,
    int DiasVencimiento,
    IReadOnlyList<QuotationLineInput> Lines);

public sealed record UpdateQuotationCommand(
    int IdTienda,
    int IdCotizacion,
    int? IdCliente,
    int? IdVendedor,
    int DiasVencimiento,
    IReadOnlyList<QuotationLineInput> Lines);

public sealed record QuotationResult(int IdCotizacion, string Number);

public sealed record QuotationListItem(
    int IdCotizacion,
    string Number,
    DateTime CreationDate,
    DateTime? FechaVencimiento,
    string ClientName,
    string SellerName,
    string Estado,
    int? IdVenta,
    string? SaleNumber,
    string UserName,
    decimal Total);

public sealed record QuotationDetailLineDto(
    int IdDetalleCotizacion,
    int IdProducto,
    string Sku,
    string Barcode,
    string ProductName,
    decimal Quantity,
    string UnitOfMeasure,
    decimal UnitPrice,
    decimal Cost,
    decimal DiscountAmount,
    string TaxName,
    decimal TaxAmount,
    decimal Total,
    string PresentationName = "",
    decimal FactorBase = 1m,
    decimal BaseQuantity = 0m,
    int? IdPresentacion = null,
    int? IdPromocion = null,
    string NombrePromocion = "",
    string TipoPromocion = "",
    decimal? ValorPromocion = null,
    DateOnly? FinPromocion = null);

public sealed record QuotationDetailDto(
    int IdCotizacion,
    string Number,
    int IdTienda,
    int? IdCliente,
    string ClientName,
    int? IdVendedor,
    string SellerName,
    string Estado,
    int? IdVenta,
    string? SaleNumber,
    int DiasVencimiento,
    DateTime CreationDate,
    DateTime? FechaVencimiento,
    string UserName,
    decimal Total,
    IReadOnlyList<QuotationDetailLineDto> Lines);

public sealed record QuotationSaleLineDto(
    int IdProducto,
    decimal Quantity,
    decimal UnitPrice,
    decimal DiscountAmount,
    int? IdPresentacion = null,
    string PresentationName = "",
    decimal FactorBase = 1m,
    decimal BaseQuantity = 0m,
    int? IdPromocion = null,
    string NombrePromocion = "",
    string TipoPromocion = "",
    decimal? ValorPromocion = null,
    DateOnly? FinPromocion = null);

public sealed record QuotationSaleDto(
    int IdCotizacion,
    string Number,
    int? IdCliente,
    string ClientDocument,
    string ClientName,
    int? IdVendedor,
    string Estado,
    int? IdVenta,
    DateTime? FechaVencimiento,
    IReadOnlyList<QuotationSaleLineDto> Lines);
