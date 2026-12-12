namespace Sbx.Application.Catalog;

public interface ICatalogAdminQueries
{
    Task<IReadOnlyList<CatalogItem>> GetCategoriasAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<CatalogItem>> GetMarcasAsync(CancellationToken cancellationToken);
}
