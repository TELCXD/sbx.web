namespace Sbx.Application.Gastos;

public sealed record GastoDto(
    int Id,
    int IdTienda,
    int? IdCategoriaGasto,
    int? IdSubcategoriaGasto,
    int? IdDetalleGasto,
    DateTime Fecha,
    string Category,
    string Subcategory,
    string Detail,
    int? IdProveedor,
    string? SupplierName,
    string? Reference,
    decimal Amount,
    string State,
    int IdUser,
    string UserName,
    DateTime CreatedAt,
    DateTime? VoidedAt,
    int? VoidedBy,
    string? VoidedByName,
    string? VoidReason);

public sealed record GastoFilter(
    DateTime? From,
    DateTime? To,
    int? IdCategoriaGasto,
    int? IdSubcategoriaGasto,
    int? IdDetalleGasto,
    int? IdProveedor,
    string? State,
    string? Term,
    int Take = 500);

public sealed record GastoWriteRequest(
    int IdTienda,
    DateTime Fecha,
    int IdCategoriaGasto,
    int IdSubcategoriaGasto,
    int IdDetalleGasto,
    string Category,
    string Subcategory,
    string Detail,
    decimal Amount,
    int? IdProveedor,
    string? Reference);

public sealed record VoidGastoCommand(
    int IdTienda,
    int GastoId,
    string? Reason);

public sealed record GastoSupplierLookupItem(
    int Id,
    string Document,
    string Name);
