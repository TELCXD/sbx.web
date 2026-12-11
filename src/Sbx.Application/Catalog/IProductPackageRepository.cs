namespace Sbx.Application.Catalog;

public interface IProductPackageRepository
{
    Task<IReadOnlyList<ProductPackageComponentDto>> GetComponentsAsync(
        int tenantId,
        int idProductoPaquete,
        CancellationToken cancellationToken);

    Task<IReadOnlyDictionary<int, IReadOnlyList<ProductPackageComponentDto>>> GetComponentsByPackageIdsAsync(
        int tenantId,
        IReadOnlyList<int> ids,
        CancellationToken cancellationToken);

    Task ReplaceComponentsAsync(
        int tenantId,
        int idProductoPaquete,
        IReadOnlyList<ProductPackageComponentRequest> components,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken);

    Task DeleteComponentsAsync(
        int tenantId,
        int idProductoPaquete,
        CancellationToken cancellationToken);
}
