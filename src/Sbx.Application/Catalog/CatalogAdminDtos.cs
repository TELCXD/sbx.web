namespace Sbx.Application.Catalog;

public enum CatalogKind
{
    Categoria,
    Marca
}

public sealed record CatalogItem(int Id, string Name);

public sealed record CatalogWriteRequest(string Name);
