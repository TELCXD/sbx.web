using Sbx.Application.Catalog;

namespace Sbx.UnitTests;

public class ProductPresentationDtosTests
{
    [Fact]
    public void ResolverPrecio_WithActivePromotion_ReturnsPromotionalPrice()
    {
        var presentation = Presentation(
            precioVenta: 12000m,
            precioPromocional: 10000m,
            promocionInicio: new DateTime(2026, 12, 1),
            promocionFin: new DateTime(2026, 12, 31));

        var price = presentation.ResolverPrecio(new DateOnly(2026, 12, 15));

        Assert.Equal(10000m, price);
    }

    [Fact]
    public void ResolverPrecio_WithExpiredPromotion_ReturnsNormalPrice()
    {
        var presentation = Presentation(
            precioVenta: 12000m,
            precioPromocional: 10000m,
            promocionInicio: new DateTime(2026, 11, 1),
            promocionFin: new DateTime(2026, 11, 30));

        var price = presentation.ResolverPrecio(new DateOnly(2026, 12, 15));

        Assert.Equal(12000m, price);
    }

    private static ProductPresentationDto Presentation(
        decimal precioVenta,
        decimal? precioPromocional,
        DateTime? promocionInicio,
        DateTime? promocionFin)
        => new(
            1,
            1,
            null,
            null,
            "Panal",
            30m,
            precioVenta,
            null,
            false,
            false,
            true,
            0,
            null,
            null,
            precioPromocional,
            promocionInicio,
            promocionFin,
            false);
}
