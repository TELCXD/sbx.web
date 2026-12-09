namespace Sbx.Application.Gastos;

public sealed record GastoCategoriaDto(
    int Id,
    string Nombre,
    int Orden,
    bool Activo);

public sealed record GastoSubcategoriaDto(
    int Id,
    int IdCategoriaGasto,
    string CategoriaNombre,
    string Nombre,
    int Orden,
    bool Activo);

public sealed record GastoDetalleDto(
    int Id,
    int IdSubcategoriaGasto,
    string CategoriaNombre,
    string SubcategoriaNombre,
    string Nombre,
    int Orden,
    bool Activo);

public sealed record GastoCatalogoWriteRequest(
    string Nombre,
    int Orden,
    bool Activo);

public sealed record GastoDetallePathDto(
    int IdCategoriaGasto,
    int IdSubcategoriaGasto,
    int IdDetalleGasto,
    string Categoria,
    string Subcategoria,
    string Detalle);

public enum GastoCatalogoTipo
{
    Categoria = 1,
    Subcategoria = 2,
    Detalle = 3
}
