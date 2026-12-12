namespace Sbx.Application.Catalog;

public interface ICatalogAdminCommands
{
    Task<int> CreateCategoriaAsync(CatalogWriteRequest request, CancellationToken cancellationToken);

    Task UpdateCategoriaAsync(int id, CatalogWriteRequest request, CancellationToken cancellationToken);

    Task DeleteCategoriaAsync(int id, CancellationToken cancellationToken);

    Task<int> CreateMarcaAsync(CatalogWriteRequest request, CancellationToken cancellationToken);

    Task UpdateMarcaAsync(int id, CatalogWriteRequest request, CancellationToken cancellationToken);

    Task DeleteMarcaAsync(int id, CancellationToken cancellationToken);
}
