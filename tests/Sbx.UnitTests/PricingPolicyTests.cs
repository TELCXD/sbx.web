using Sbx.Domain.Pricing;

namespace Sbx.UnitTests;

public class PricingPolicyTests
{
    private static readonly DateOnly Today = new(2026, 11, 28);

    [Fact]
    public void Resolve_PrefersCustomerPrice()
    {
        var context = new PricingContext(
            100m,
            80m,
            90m,
            Today.AddDays(-1),
            Today.AddDays(1),
            10m,
            Today.AddDays(1));

        var result = PricingPolicy.Resolve(context, Today);

        Assert.Equal(80m, result.UnitPrice);
        Assert.Equal("Precio cliente", result.Source);
    }

    [Fact]
    public void Resolve_UsesActiveListPriceWhenCustomerPriceMissing()
    {
        var context = new PricingContext(100m, null, 90m, Today.AddDays(-1), Today.AddDays(1), null, null);

        var result = PricingPolicy.Resolve(context, Today);

        Assert.Equal(90m, result.UnitPrice);
        Assert.Equal("Lista de precios", result.Source);
    }

    [Fact]
    public void Resolve_AppliesPromotionWhenNoOtherPriceExists()
    {
        var context = new PricingContext(100m, null, null, null, null, 15m, Today.AddDays(1));

        var result = PricingPolicy.Resolve(context, Today);

        Assert.Equal(85m, result.UnitPrice);
        Assert.Equal("Promoción", result.Source);
    }

    [Fact]
    public void Resolve_FallsBackToBasePrice()
    {
        var context = new PricingContext(100m, null, null, null, null, null, null);

        var result = PricingPolicy.Resolve(context, Today);

        Assert.Equal(100m, result.UnitPrice);
        Assert.Equal("Precio base", result.Source);
    }
}
