using Sbx.Application.Receipts;

namespace Sbx.Application.Sales;

public sealed record SaleItemInput(
    int IdProducto,
    decimal Quantity,
    decimal? UnitPrice = null,
    decimal DiscountPercent = 0,
    decimal? DiscountAmount = null,
    int? IdPresentacion = null,
    string? Lot = null,
    DateOnly? Expiration = null,
    string? Barcode = null,
    bool ApplyPromotion = true,
    int? IdPromocion = null,
    string? PromotionName = null,
    string? PromotionType = null,
    decimal? PromotionValue = null,
    DateOnly? PromotionEndDate = null);

public sealed record SalePaymentInput(
    int IdMetodoPago,
    int IdBanco,
    decimal Amount,
    decimal Received,
    string? Reference);

public sealed record CreateSaleCommand(
    int IdTienda,
    int? IdCliente,
    int IdVendedor,
    int IdMetodoPago,
    IReadOnlyList<SaleItemInput> Items,
    IReadOnlyList<SalePaymentInput> Payments,
    int? IdCotizacion = null,
    int? IdVentaSuspendida = null,
    string? TerminalCode = null);

public sealed record CreateSaleResult(
    int IdVenta,
    string Number,
    decimal Total,
    decimal Paid,
    PosReceiptResult? Receipt = null);

public sealed record SellerListItem(int IdVendedor, string Name);

public sealed record ClientListItem(int IdCliente, string Document, string Name);

public sealed record PaymentMethodListItem(int IdMetodoPago, string Code, string Name, bool AllowsChange);

public sealed record BankListItem(int IdBanco, string Name);

public sealed record SaleListItem(
    int IdVenta,
    string Number,
    DateTime CreationDate,
    string ClientName,
    string SellerName,
    string PaymentMethodName,
    string Estado,
    decimal Total,
    decimal Paid,
    string UserActionName = "",
    decimal CreditedTotal = 0m);

public sealed record SaleDetailLineDto(
    int IdProducto,
    string Sku,
    string Barcode,
    string ProductName,
    decimal Quantity,
    decimal UnitPrice,
    decimal Cost,
    decimal DiscountAmount,
    decimal TaxAmount,
    string TaxName,
    DateOnly? Expiration,
    string Lot,
    string PresentationName = "",
    decimal FactorBase = 1m,
    decimal BaseQuantity = 0m,
    int? IdPromocion = null,
    string NombrePromocion = "",
    string TipoPromocion = "",
    decimal? ValorPromocion = null,
    DateOnly? FinPromocion = null);

public sealed record SaleDetailPaymentDto(
    int IdMetodoPago,
    string MethodName,
    int IdBanco,
    string BankName,
    decimal Amount,
    decimal Received,
    string? Reference,
    string MethodCode = "",
    DateTime CreatedAt = default);

public sealed record SaleDetailDto(
    int IdVenta,
    string Number,
    DateTime CreationDate,
    string ClientName,
    string SellerName,
    string PaymentMethodName,
    string Estado,
    decimal Total,
    decimal Paid,
    IReadOnlyList<SaleDetailLineDto> Lines,
    IReadOnlyList<SaleDetailPaymentDto> Payments,
    string UserActionName = "");
