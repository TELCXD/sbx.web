namespace Sbx.Application.Catalog;

public interface IProductPresentationRepository
{
    Task<IReadOnlyList<ProductPresentationDto>> GetByProductAsync(
        int tenantId,
        int idProducto,
        bool includeInactive,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<int, ProductPresentationDto>> GetPrincipalByProductIdsAsync(
        int tenantId,
        IReadOnlyList<int> ids,
        CancellationToken cancellationToken);

    Task<ProductPresentationDto?> GetByIdAsync(
        int tenantId,
        int idPresentacion,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<ProductPresentationDto>> GetByBarcodeAsync(
        int tenantId,
        string barcode,
        CancellationToken cancellationToken);

    Task<int> CreateAsync(
        int tenantId,
        ProductPresentationWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdateAsync(
        int tenantId,
        int idPresentacion,
        ProductPresentationWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task EnsureBaseAsync(
        int tenantId,
        int idProducto,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<ProductPresentationDto?> GetBaseAsync(
        int tenantId,
        int idProducto,
        CancellationToken cancellationToken);

    Task UpdateBaseAsync(
        int tenantId,
        int idProducto,
        string nombre,
        decimal precioVenta,
        string? codigoBarras,
        bool permiteCantidadDecimal,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task<bool> UpdatePriceAsync(
        int tenantId,
        int idPresentacion,
        decimal precioVenta,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task UpdateBaseMetadataAsync(
        int tenantId,
        int idProducto,
        string? codigoInterno,
        decimal? precioPromocional,
        DateTime? promocionInicio,
        DateTime? promocionFin,
        bool esPrincipal,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task ClearPrincipalExceptAsync(
        int tenantId,
        int idProducto,
        int? idPresentacion,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task SetPrincipalAsync(
        int tenantId,
        int idPresentacion,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task EnsurePrincipalAsync(
        int tenantId,
        int idProducto,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task DeactivateNonBaseAsync(
        int tenantId,
        int idProducto,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);
}
