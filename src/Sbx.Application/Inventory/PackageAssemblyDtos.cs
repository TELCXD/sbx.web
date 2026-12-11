namespace Sbx.Application.Inventory;

public sealed record PackageAssemblyRequest(
    int IdTienda,
    int IdProductoPaquete,
    decimal Cantidad,
    DateOnly? Expiration,
    string? Comentario);

public sealed record PackageAssemblyResult(
    int IdArmado,
    string Numero,
    string Lote,
    decimal Cantidad,
    decimal CostoTotal,
    decimal CostoUnitario);

public sealed record PackageAssemblyLinePreview(
    int IdProducto,
    string ProductName,
    int? IdPresentacion,
    string? PresentationName,
    decimal CantidadPorPaquete,
    decimal Requerido,
    decimal Disponible,
    decimal CostoUnitarioEstimado);

public sealed record PackageAssemblyPreview(
    int IdProductoPaquete,
    string ProductName,
    decimal Cantidad,
    IReadOnlyList<PackageAssemblyLinePreview> Lines,
    decimal CostoTotalEstimado,
    decimal CostoUnitarioEstimado,
    DateOnly? SuggestedExpiration,
    bool CanAssemble,
    string? Message);

public sealed record PackageAssemblyListItem(
    int IdArmado,
    string Numero,
    DateTime CreationDate,
    string PackageName,
    decimal Cantidad,
    string Lote,
    DateOnly? Expiration,
    decimal CostoTotal,
    decimal CostoUnitario,
    string Estado,
    string UserName);

public sealed record PackageAssemblyComponentDto(
    int IdProducto,
    int? IdPresentacion,
    string? PresentationName,
    decimal FactorPresentacion,
    decimal CantidadBase,
    decimal CantidadPorPaquete,
    decimal CostoUnitario,
    string Lot,
    DateOnly Expiration);

public sealed record PackageAssemblyDto(
    int IdArmado,
    int IdProductoPaquete,
    string Numero,
    string Lote,
    DateOnly? Expiration,
    decimal Cantidad,
    decimal CostoTotal,
    decimal CostoUnitario,
    string Estado,
    IReadOnlyList<PackageAssemblyComponentDto> Components);
