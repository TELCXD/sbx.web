using Sbx.Application.Sales;

namespace Sbx.Application.Separados;

public sealed record SeparadoPaymentInput(
    int IdMetodoPago,
    int IdBanco,
    decimal Amount,
    decimal Received,
    string? Reference);

public sealed record SeparadoCreateRequest(
    int IdTienda,
    int IdCliente,
    int IdVendedor,
    DateOnly? FechaVencimiento,
    IReadOnlyList<SuspendedSaleLineInput> Lines,
    IReadOnlyList<SeparadoPaymentInput> Payments);

public sealed record SeparadoAbonoRequest(
    int IdTienda,
    int IdSeparado,
    int IdMetodoPago,
    int IdBanco,
    decimal Amount,
    decimal Received,
    string? Reference);

public sealed record SeparadoCancelRequest(
    int IdTienda,
    int IdSeparado,
    string? Motivo = null);

public sealed record SeparadoOperationResult(
    int IdSeparado,
    string Numero,
    decimal Total,
    decimal Abonado,
    decimal Saldo,
    bool Facturado,
    int? IdVenta = null,
    string? SaleNumber = null,
    int? IdAbono = null,
    decimal? Change = null);

public sealed record SeparadoLineDto(
    int IdProducto,
    string? Sku,
    string? Barcode,
    string ProductName,
    decimal Quantity,
    string? UnitOfMeasure,
    decimal UnitPrice,
    decimal Cost,
    decimal DiscountAmount,
    decimal TaxAmount,
    string TaxName,
    int? IdPresentacion = null,
    decimal FactorBase = 1m,
    decimal BaseQuantity = 0m,
    string? Lot = null,
    DateOnly? Expiration = null,
    int? IdPromocion = null,
    string? NombrePromocion = null,
    string? TipoPromocion = null,
    decimal? ValorPromocion = null,
    DateOnly? FinPromocion = null);

public sealed record SeparadoAbonoDto(
    int IdAbono,
    int IdMetodoPago,
    string MethodCode,
    string MethodName,
    int IdBanco,
    string BankName,
    decimal Amount,
    decimal Received,
    decimal Change,
    string? Reference,
    DateTime CreatedAt,
    string UserName);

public sealed record SeparadoDto(
    int Id,
    string Numero,
    int IdTienda,
    int? IdCliente,
    string ClientName,
    int? IdVendedor,
    string SellerName,
    string Estado,
    decimal Total,
    decimal Abonado,
    decimal Saldo,
    DateTime CreatedAt,
    DateOnly? FechaVencimiento,
    int? IdVenta,
    string? SaleNumber,
    string UserName,
    IReadOnlyList<SeparadoLineDto> Lines,
    IReadOnlyList<SeparadoAbonoDto> Abonos);

public sealed record SeparadoListItem(
    int Id,
    string Numero,
    DateTime CreatedAt,
    string ClientName,
    string SellerName,
    decimal Total,
    decimal Abonado,
    decimal Saldo,
    string Estado,
    DateOnly? FechaVencimiento,
    int? IdVenta,
    string? SaleNumber);

public sealed record SeparadoStockReservation(
    int IdProducto,
    string CodigoLote,
    DateOnly FechaVencimiento,
    decimal CantidadBase,
    decimal CostoUnitario,
    int? IdPresentacion,
    string? NombrePresentacion,
    decimal FactorPresentacion,
    decimal CantidadPresentacion);

public sealed record SeparadoCreated(int Id, string Numero);

public interface ISeparadoRepository
{
    Task<SeparadoCreated> CreateAsync(
        int idTienda,
        int idCliente,
        int idVendedor,
        int idMetodoPago,
        DateOnly? fechaVencimiento,
        decimal total,
        int userId,
        DateTime now,
        IReadOnlyList<SuspendedSaleLineInput> lines,
        IReadOnlyList<SeparadoStockReservation> reservations,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SeparadoListItem>> ListAsync(
        int idTienda,
        string? term,
        string? estado,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken);

    Task<SeparadoDto?> GetByIdAsync(
        int idTienda,
        int idSeparado,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SeparadoStockReservation>> GetReservationsAsync(
        int idTienda,
        int idSeparado,
        CancellationToken cancellationToken);

    Task<int> AddAbonoAsync(
        int idTienda,
        int idSeparado,
        int idMetodoPago,
        int idBanco,
        decimal amount,
        decimal received,
        decimal change,
        string? reference,
        int? sessionId,
        int userId,
        DateTime now,
        bool updateTotals,
        CancellationToken cancellationToken);

    Task MarkInvoicedAsync(
        int idTienda,
        int idSeparado,
        int idVenta,
        int userId,
        DateTime now,
        CancellationToken cancellationToken);

    Task MarkCancelledAsync(
        int idTienda,
        int idSeparado,
        int userId,
        DateTime now,
        CancellationToken cancellationToken);
}

public interface ISeparadoService
{
    Task<SeparadoOperationResult> CreateAsync(
        SeparadoCreateRequest request,
        CancellationToken cancellationToken);

    Task<SeparadoOperationResult> RegisterAbonoAsync(
        SeparadoAbonoRequest request,
        CancellationToken cancellationToken);

    Task<SeparadoOperationResult> CancelAsync(
        SeparadoCancelRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SeparadoListItem>> ListAsync(
        int idTienda,
        string? term,
        string? estado,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken);

    Task<SeparadoDto?> GetByIdAsync(
        int idTienda,
        int idSeparado,
        CancellationToken cancellationToken);
}
