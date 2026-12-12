namespace Sbx.Application.Catalog;

public interface ICatalogAdminRepository
{
    Task<IReadOnlyList<CatalogItem>> GetCategoriasAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<CatalogItem>> GetMarcasAsync(CancellationToken cancellationToken);

    Task<int> CreateCategoriaAsync(string name, CancellationToken cancellationToken);

    Task<bool> UpdateCategoriaAsync(int id, string name, CancellationToken cancellationToken);

    Task<bool> DeleteCategoriaAsync(int id, CancellationToken cancellationToken);

    Task<int> CountCategoriaProductsAsync(int id, CancellationToken cancellationToken);

    Task<int> CreateMarcaAsync(string name, CancellationToken cancellationToken);

    Task<bool> UpdateMarcaAsync(int id, string name, CancellationToken cancellationToken);

    Task<bool> DeleteMarcaAsync(int id, CancellationToken cancellationToken);

    Task<int> CountMarcaProductsAsync(int id, CancellationToken cancellationToken);
}
