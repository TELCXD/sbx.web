namespace Sbx.Application.Catalog;

public sealed record ProductPackageComponentDto(
    int IdComponente,
    int IdProductoPaquete,
    int IdProducto,
    string ProductName,
    string? Sku,
    int? IdPresentacion,
    string? PresentationName,
    decimal FactorPresentacion,
    decimal Cantidad,
    decimal CantidadBase,
    int Orden);

public sealed record ProductPackageComponentDraft(
    int IdProducto,
    int? IdPresentacion,
    decimal Cantidad);

public sealed record ProductPackageComponentRequest(
    int IdProducto,
    int? IdPresentacion,
    string? PresentationName,
    decimal FactorPresentacion,
    decimal Cantidad,
    decimal CantidadBase,
    int Orden);
