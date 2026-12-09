namespace Sbx.Application.Gastos;

public interface IGastoCatalogoRepository
{
    Task<IReadOnlyList<GastoCategoriaDto>> GetCategoriasAsync(
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoSubcategoriaDto>> GetSubcategoriasAsync(
        int idCategoriaGasto,
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<GastoDetalleDto>> GetDetallesAsync(
        int idSubcategoriaGasto,
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<GastoCategoriaDto?> GetCategoriaAsync(
        int idCategoriaGasto,
        CancellationToken cancellationToken);

    Task<GastoSubcategoriaDto?> GetSubcategoriaAsync(
        int idSubcategoriaGasto,
        CancellationToken cancellationToken);

    Task<GastoDetalleDto?> GetDetalleAsync(
        int idDetalleGasto,
        CancellationToken cancellationToken);

    Task<GastoDetallePathDto?> GetDetallePathAsync(
        int idDetalleGasto,
        CancellationToken cancellationToken);

    Task<int> CreateCategoriaAsync(
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateCategoriaAsync(
        int idCategoriaGasto,
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken);

    Task<int> CreateSubcategoriaAsync(
        int idCategoriaGasto,
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateSubcategoriaAsync(
        int idSubcategoriaGasto,
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken);

    Task<int> CreateDetalleAsync(
        int idSubcategoriaGasto,
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateDetalleAsync(
        int idDetalleGasto,
        string nombre,
        int orden,
        bool activo,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> CategoriaNombreExistsAsync(
        string nombre,
        int? excludeId,
        CancellationToken cancellationToken);

    Task<bool> SubcategoriaNombreExistsAsync(
        int idCategoriaGasto,
        string nombre,
        int? excludeId,
        CancellationToken cancellationToken);

    Task<bool> DetalleNombreExistsAsync(
        int idSubcategoriaGasto,
        string nombre,
        int? excludeId,
        CancellationToken cancellationToken);
}
