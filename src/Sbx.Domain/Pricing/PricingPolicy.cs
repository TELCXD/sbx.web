namespace Sbx.Domain.Pricing;

public sealed record PricingContext(
    decimal BasePrice,
    decimal? CustomerPrice,
    decimal? ListPrice,
    DateOnly? ListStartDate,
    DateOnly? ListEndDate,
    decimal? PromotionPercent,
    DateOnly? PromotionEndDate);

public sealed record PriceResolution(decimal UnitPrice, string Source);

public static class PricingPolicy
{
    public static PriceResolution Resolve(PricingContext context, DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (context.CustomerPrice is decimal customerPrice && customerPrice >= 0)
        {
            return new PriceResolution(customerPrice, "Precio cliente");
        }

        if (context.ListPrice is decimal listPrice
            && IsValid(context.ListStartDate, context.ListEndDate, today))
        {
            return new PriceResolution(listPrice, "Lista de precios");
        }

        if (context.PromotionPercent is decimal percent
            && percent > 0
            && (context.PromotionEndDate is null || context.PromotionEndDate >= today))
        {
            var discounted = decimal.Round(context.BasePrice * (1m - percent / 100m), 2, MidpointRounding.AwayFromZero);
            return new PriceResolution(discounted, "Promoción");
        }

        return new PriceResolution(context.BasePrice, "Precio base");
    }

    private static bool IsValid(DateOnly? start, DateOnly? end, DateOnly today)
        => (start is null || start <= today) && (end is null || end >= today);
}
