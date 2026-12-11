namespace Sbx.Application.Inventory;

public interface IPackageAssemblyRepository
{
    Task<int> CreateHeaderAsync(
        int tenantId,
        int idTienda,
        int idProductoPaquete,
        decimal cantidad,
        DateOnly? expiration,
        decimal costoTotal,
        decimal costoUnitario,
        string? comentario,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task UpdateNumberAsync(
        int tenantId,
        int idArmado,
        string numero,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task CreateDetailAsync(
        int tenantId,
        int idArmado,
        int idProducto,
        int? idPresentacion,
        string? presentationName,
        decimal factorPresentacion,
        decimal cantidadBase,
        decimal cantidadPresentacion,
        decimal cantidadPorPaquete,
        decimal costoUnitario,
        string lot,
        DateOnly expiration,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<PackageAssemblyDto?> GetByLotAsync(
        int tenantId,
        int idTienda,
        int idProducto,
        string lot,
        CancellationToken cancellationToken);

    Task<PackageAssemblyDto?> GetByIdAsync(
        int tenantId,
        int idTienda,
        int idArmado,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PackageAssemblyListItem>> ListAsync(
        int tenantId,
        int idTienda,
        string? term,
        bool includeAnnulled,
        int take,
        CancellationToken cancellationToken);

    Task<bool> HasSalesForLotAsync(
        int tenantId,
        int idTienda,
        int idProducto,
        string lot,
        CancellationToken cancellationToken);

    Task MarkAnnulledAsync(
        int tenantId,
        int idArmado,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
}
