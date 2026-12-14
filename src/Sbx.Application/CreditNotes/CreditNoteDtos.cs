namespace Sbx.Application.CreditNotes;

public sealed record CreateCreditNoteCommand(
    int IdTienda,
    int IdVenta,
    string Motivo);

public sealed record CreateCreditNoteResult(
    int IdNotaCredito,
    string Number,
    decimal Total);

public sealed record CreditNoteSaleListItem(
    int IdVenta,
    string Number,
    DateTime CreationDate,
    string ClientName,
    decimal Total);

public sealed record CreditNoteSaleLineDto(
    int IdDetalleVenta,
    int IdProducto,
    string Sku,
    string Barcode,
    string ProductName,
    decimal Quantity,
    string UnitOfMeasure,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal TaxAmount,
    string TaxName,
    decimal Cost,
    DateOnly? Expiration,
    bool IsInventoryTracked,
    int? IdPresentacion = null,
    string PresentationName = "",
    decimal FactorBase = 1m,
    decimal BaseQuantity = 0m,
    string Lot = "",
    int? IdPromocion = null,
    string NombrePromocion = "",
    string TipoPromocion = "",
    decimal? ValorPromocion = null,
    DateOnly? FinPromocion = null,
    string? TipoProducto = null)
{
    public decimal Total => decimal.Round(
        UnitPrice * Quantity - DiscountAmount + TaxAmount,
        2,
        MidpointRounding.AwayFromZero);
}

public sealed record CreditNoteSaleDto(
    int IdVenta,
    string Number,
    DateTime CreationDate,
    string ClientName,
    string SellerName,
    string Estado,
    decimal Total,
    IReadOnlyList<CreditNoteSaleLineDto> Lines,
    string UserActionName = "");

public sealed record CreditNoteListItem(
    int IdNotaCredito,
    string Number,
    int IdVenta,
    string SaleNumber,
    DateTime CreationDate,
    string ClientName,
    string? Motivo,
    string Estado,
    string? EstadoDIAN,
    string UserName,
    decimal Total);

public sealed record CreditNoteDetailLineDto(
    int IdDetalleVenta,
    int IdProducto,
    string Sku,
    string Barcode,
    string ProductName,
    decimal Quantity,
    string UnitOfMeasure,
    decimal UnitPrice,
    decimal DiscountAmount,
    decimal TaxAmount,
    string TaxName,
    DateOnly? Expiration,
    decimal Total,
    string PresentationName = "",
    decimal FactorBase = 1m,
    decimal BaseQuantity = 0m,
    string Lot = "",
    int? IdPromocion = null,
    string NombrePromocion = "",
    string TipoPromocion = "",
    decimal? ValorPromocion = null,
    DateOnly? FinPromocion = null);

public sealed record CreditNoteDetailDto(
    int IdNotaCredito,
    string Number,
    int IdVenta,
    string SaleNumber,
    DateTime CreationDate,
    string ClientName,
    string? Motivo,
    string Estado,
    string? EstadoDIAN,
    string UserName,
    decimal Total,
    IReadOnlyList<CreditNoteDetailLineDto> Lines);
