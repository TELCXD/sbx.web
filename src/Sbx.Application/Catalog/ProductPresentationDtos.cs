namespace Sbx.Application.Catalog;

public sealed record ProductPresentationDto(
    int Id,
    int IdProducto,
    int? IdPresentacionPadre,
    string? ParentName,
    string Nombre,
    decimal FactorBase,
    decimal PrecioVenta,
    string? CodigoBarras,
    bool PermiteCantidadDecimal,
    bool EsBase,
    bool Activo,
    int Orden,
    decimal? CantidadEnPadre = null,
    string? CodigoInterno = null,
    decimal? PrecioPromocional = null,
    DateTime? PromocionInicio = null,
    DateTime? PromocionFin = null,
    bool EsPrincipal = false,
    decimal? PromotionPrice = null,
    string? PromotionName = null,
    int? IdPromotion = null,
    string? PromotionType = null,
    decimal? PromotionValue = null,
    DateTime? PromotionEndDate = null)
{
    public bool TienePromocionActiva(DateOnly fecha)
    {
        var day = fecha.ToDateTime(TimeOnly.MinValue);
        return PrecioPromocional is not null
               && (PromocionInicio is null || PromocionInicio.Value.Date <= day)
               && (PromocionFin is null || PromocionFin.Value.Date >= day);
    }

    public decimal ResolverPrecio(DateOnly fecha)
    {
        var legacyPrice = TienePromocionActiva(fecha) ? PrecioPromocional : null;
        if (PromotionPrice is decimal promotionPrice
            && legacyPrice is decimal legacy)
        {
            return Math.Min(promotionPrice, legacy);
        }

        return PromotionPrice ?? legacyPrice ?? PrecioVenta;
    }

    public decimal Costo(decimal costoBase)
        => decimal.Round(costoBase * FactorBase, 4, MidpointRounding.AwayFromZero);

    public decimal Equivalente(decimal cantidadBase)
        => FactorBase > 0m
            ? decimal.Round(cantidadBase / FactorBase, 4, MidpointRounding.AwayFromZero)
            : 0m;
}

public sealed record ProductPresentationWriteRequest(
    int IdProducto,
    int? IdPresentacionPadre,
    string Nombre,
    decimal FactorBase,
    decimal PrecioVenta,
    string? CodigoBarras,
    bool PermiteCantidadDecimal,
    bool Activo,
    int Orden,
    decimal? CantidadEnPadre = null,
    string? CodigoInterno = null,
    decimal? PrecioPromocional = null,
    DateTime? PromocionInicio = null,
    DateTime? PromocionFin = null,
    bool EsPrincipal = false);
