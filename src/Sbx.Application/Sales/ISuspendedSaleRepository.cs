namespace Sbx.Application.Sales;

public interface ISuspendedSaleRepository
{
    Task<int> CreateAsync(
        int idTienda,
        int idUser,
        SuspendedSaleWriteRequest request,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int idTienda,
        int idVentaSuspendida,
        int? idUser,
        int idUserAction,
        SuspendedSaleWriteRequest request,
        DateTime now,
        CancellationToken cancellationToken);

    Task<SuspendedSaleDto?> GetByIdAsync(
        int idTienda,
        int idVentaSuspendida,
        int? idUser,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<SuspendedSaleListItem>> ListAsync(
        int idTienda,
        int? idUser,
        int take,
        CancellationToken cancellationToken);

    Task<int> CountAsync(
        int idTienda,
        int? idUser,
        CancellationToken cancellationToken);

    Task<bool> MarkInvoicedAsync(
        int idTienda,
        int idVentaSuspendida,
        int idVenta,
        int? idUser,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> CancelAsync(
        int idTienda,
        int idVentaSuspendida,
        int? idUser,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
}
