namespace Sbx.Application.Gastos;

public interface IGastoRepository
{
    Task<IReadOnlyList<GastoDto>> ListAsync(
        int idTienda,
        int? idUser,
        GastoFilter filter,
        CancellationToken cancellationToken);

    Task<GastoDto?> GetByIdAsync(
        int idTienda,
        int gastoId,
        int? idUser,
        CancellationToken cancellationToken);

    Task<int> CreateAsync(
        int idTienda,
        int idUser,
        GastoWriteRequest request,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int idTienda,
        int gastoId,
        int? idUser,
        GastoWriteRequest request,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> VoidAsync(
        int idTienda,
        int gastoId,
        int? idUser,
        int voidedBy,
        string? reason,
        DateTime now,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoSupplierLookupItem>> SearchSuppliersAsync(
        string? term,
        int take,
        CancellationToken cancellationToken);
}
