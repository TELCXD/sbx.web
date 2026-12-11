namespace Sbx.Application.Inventory;

public interface IAssemblePackageUseCase
{
    Task<PackageAssemblyPreview> PreviewAsync(
        int idTienda,
        int idProductoPaquete,
        decimal cantidad,
        CancellationToken cancellationToken);

    Task<PackageAssemblyResult> ExecuteAsync(
        PackageAssemblyRequest request,
        CancellationToken cancellationToken);

    Task<IReadOnlyList<PackageAssemblyListItem>> ListAsync(
        int idTienda,
        string? term,
        bool includeAnnulled,
        int take,
        CancellationToken cancellationToken);

    Task AnnulAsync(
        int idTienda,
        int idArmado,
        CancellationToken cancellationToken);
}
