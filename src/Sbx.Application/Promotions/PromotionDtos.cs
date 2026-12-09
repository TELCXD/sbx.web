namespace Sbx.Application.Promotions;

public static class PromotionTypeNames
{
    public const string Percentage = "Porcentaje";
    public const string FixedValue = "ValorFijo";
}

public enum PromotionStatus
{
    Active,
    Scheduled,
    Expired,
    Inactive
}

public sealed record PromotionTypeOption(
    int Id,
    string Name);

public sealed record PromotionTargetDto(
    int IdProducto,
    string? Sku,
    string? Barcode,
    string ProductName,
    int? IdPresentacion,
    string? PresentationName);

public sealed record PromotionListItem(
    int IdPromocion,
    string Nombre,
    string Tipo,
    decimal? Porcentaje,
    decimal? Valor,
    DateOnly? FechaInicio,
    DateOnly? FechaFin,
    bool Activo,
    int TargetCount,
    DateTime? CreationDate);

public sealed record PromotionDetailsDto(
    int IdPromocion,
    string Nombre,
    int IdTipoPromocion,
    string Tipo,
    decimal? Porcentaje,
    decimal? Valor,
    DateOnly? FechaInicio,
    DateOnly? FechaFin,
    bool Activo,
    DateTime? CreationDate,
    DateTime? UpdateDate,
    IReadOnlyList<PromotionTargetDto> Targets);

public sealed record PromotionTargetInput(
    int IdProducto,
    int? IdPresentacion = null);

public sealed record PromotionWriteRequest(
    string Nombre,
    int IdTipoPromocion,
    decimal? Porcentaje,
    decimal? Valor,
    DateOnly? FechaInicio,
    DateOnly? FechaFin,
    bool Activo,
    IReadOnlyList<PromotionTargetInput> Targets);

public sealed record PromotionFilter(
    string? Term = null,
    bool? Active = null,
    int? IdTipoPromocion = null);

public sealed record PromotionPricingRule(
    int IdPromocion,
    string Nombre,
    string Tipo,
    decimal? Porcentaje,
    decimal? Valor,
    int IdProducto,
    int? IdPresentacion,
    DateOnly? FechaFin = null);

public sealed record PromotionPriceResult(
    decimal BasePrice,
    decimal FinalPrice,
    int? IdPromocion,
    string? NombrePromocion,
    decimal DiscountAmount,
    string? Tipo = null,
    decimal? Porcentaje = null,
    decimal? Valor = null,
    DateOnly? FechaFin = null)
{
    public bool HasPromotion => IdPromocion is not null;

    public static PromotionPriceResult None(decimal basePrice)
        => new(basePrice, basePrice, null, null, 0m);
}
