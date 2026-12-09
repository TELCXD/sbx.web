using Sbx.Application.Abstractions;
using Sbx.Application.Catalog;

namespace Sbx.Application.Promotions;

public interface IPromotionPricingService
{
    Task<IReadOnlyDictionary<int, PromotionPriceResult>> ResolveForProductAsync(
        int idProducto,
        IReadOnlyList<ProductPresentationDto> presentations,
        CancellationToken cancellationToken);

    Task<PromotionPriceResult> ResolveAsync(
        int idProducto,
        int? idPresentacion,
        decimal basePrice,
        CancellationToken cancellationToken);
}

public sealed class PromotionPricingService(
    IPromotionRepository repository,
    IClock clock) : IPromotionPricingService
{
    public async Task<IReadOnlyDictionary<int, PromotionPriceResult>> ResolveForProductAsync(
        int idProducto,
        IReadOnlyList<ProductPresentationDto> presentations,
        CancellationToken cancellationToken)
    {
        if (presentations.Count == 0)
        {
            return new Dictionary<int, PromotionPriceResult>();
        }

        var today = await clock.TodayAsync(cancellationToken);
        var rules = await repository.GetActiveForPricingAsync(
            [idProducto],
            today,
            cancellationToken);

        return presentations.ToDictionary(
            presentation => presentation.Id,
            presentation => Resolve(
                presentation.PrecioVenta,
                presentation.Id,
                rules));
    }

    public async Task<PromotionPriceResult> ResolveAsync(
        int idProducto,
        int? idPresentacion,
        decimal basePrice,
        CancellationToken cancellationToken)
    {
        if (basePrice <= 0m)
        {
            return PromotionPriceResult.None(basePrice);
        }

        var today = await clock.TodayAsync(cancellationToken);
        var rules = await repository.GetActiveForPricingAsync(
            [idProducto],
            today,
            cancellationToken);

        return Resolve(basePrice, idPresentacion, rules);
    }

    private static PromotionPriceResult Resolve(
        decimal basePrice,
        int? idPresentacion,
        IReadOnlyList<PromotionPricingRule> rules)
    {
        if (basePrice <= 0m)
        {
            return PromotionPriceResult.None(basePrice);
        }

        PromotionPricingRule? winner = null;
        var bestPrice = basePrice;

        foreach (var rule in rules)
        {
            if (rule.IdProducto <= 0)
            {
                continue;
            }

            if (rule.IdPresentacion is int rulePresentationId
                && rulePresentationId != idPresentacion)
            {
                continue;
            }

            var finalPrice = CalculatePrice(basePrice, rule);
            if (finalPrice >= bestPrice)
            {
                if (finalPrice == bestPrice
                    && winner is not null
                    && winner.IdPresentacion is null
                    && rule.IdPresentacion is not null)
                {
                    winner = rule;
                }

                continue;
            }

            bestPrice = finalPrice;
            winner = rule;
        }

        return winner is null
            ? PromotionPriceResult.None(basePrice)
            : new PromotionPriceResult(
                basePrice,
                bestPrice,
                winner.IdPromocion,
                winner.Nombre,
                decimal.Round(basePrice - bestPrice, 2, MidpointRounding.AwayFromZero),
                winner.Tipo,
                winner.Porcentaje,
                winner.Valor,
                winner.FechaFin);
    }

    private static decimal CalculatePrice(decimal basePrice, PromotionPricingRule rule)
    {
        decimal finalPrice;

        if (string.Equals(rule.Tipo, PromotionTypeNames.Percentage, StringComparison.OrdinalIgnoreCase))
        {
            var percentage = decimal.Clamp(rule.Porcentaje ?? 0m, 0m, 100m);
            finalPrice = basePrice * (1m - percentage / 100m);
        }
        else if (string.Equals(rule.Tipo, PromotionTypeNames.FixedValue, StringComparison.OrdinalIgnoreCase))
        {
            finalPrice = basePrice - decimal.Clamp(rule.Valor ?? 0m, 0m, basePrice);
        }
        else
        {
            return basePrice;
        }

        finalPrice = decimal.Round(finalPrice, 2, MidpointRounding.AwayFromZero);
        return decimal.Clamp(finalPrice, 0m, basePrice);
    }
}
