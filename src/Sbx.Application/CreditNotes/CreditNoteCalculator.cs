namespace Sbx.Application.CreditNotes;

public sealed record CreditNoteLineAmounts(
    decimal Quantity,
    decimal BaseQuantity,
    decimal DiscountAmount,
    decimal TaxAmount,
    decimal Total);

public static class CreditNoteCalculator
{
    private const decimal QuantityTolerance = 0.00005m;

    public static decimal GetRemainingQuantity(CreditNoteSaleLineDto line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var remaining = line.Quantity - line.CreditedQuantity;
        return remaining > 0m
            ? decimal.Round(remaining, 4, MidpointRounding.AwayFromZero)
            : 0m;
    }

    public static CreditNoteLineAmounts Calculate(
        CreditNoteSaleLineDto line,
        decimal quantity)
    {
        ArgumentNullException.ThrowIfNull(line);

        var normalizedQuantity = decimal.Round(quantity, 4, MidpointRounding.AwayFromZero);
        if (normalizedQuantity <= 0m)
        {
            return new CreditNoteLineAmounts(0m, 0m, 0m, 0m, 0m);
        }

        if (line.Quantity <= 0m)
        {
            throw new InvalidOperationException("La línea de venta no tiene cantidad para acreditar.");
        }

        var cumulativeQuantity = line.CreditedQuantity + normalizedQuantity;
        var fullyCredited = cumulativeQuantity >= line.Quantity - QuantityTolerance;
        if (fullyCredited)
        {
            cumulativeQuantity = line.Quantity;
        }

        decimal discountAmount;
        decimal taxAmount;
        decimal baseQuantity;

        if (fullyCredited)
        {
            discountAmount = RoundMoney(line.DiscountAmount - line.CreditedDiscountAmount);
            taxAmount = RoundMoney(line.TaxAmount - line.CreditedTaxAmount);
            baseQuantity = RoundQuantity(line.BaseQuantity - line.CreditedBaseQuantity);
        }
        else
        {
            var ratio = cumulativeQuantity / line.Quantity;
            discountAmount = RoundMoney(line.DiscountAmount * ratio) - line.CreditedDiscountAmount;
            taxAmount = RoundMoney(line.TaxAmount * ratio) - line.CreditedTaxAmount;

            var factorBase = line.FactorBase > 0m ? line.FactorBase : 1m;
            var totalBaseQuantity = line.BaseQuantity > 0m
                ? line.BaseQuantity
                : line.Quantity * factorBase;
            baseQuantity = RoundQuantity(totalBaseQuantity * ratio) - line.CreditedBaseQuantity;
        }

        discountAmount = Math.Max(0m, RoundMoney(discountAmount));
        taxAmount = Math.Max(0m, RoundMoney(taxAmount));
        baseQuantity = Math.Max(0m, RoundQuantity(baseQuantity));

        var total = RoundMoney(line.UnitPrice * normalizedQuantity - discountAmount + taxAmount);
        return new CreditNoteLineAmounts(
            normalizedQuantity,
            baseQuantity,
            discountAmount,
            taxAmount,
            total);
    }

    private static decimal RoundMoney(decimal value)
        => decimal.Round(value, 2, MidpointRounding.AwayFromZero);

    private static decimal RoundQuantity(decimal value)
        => decimal.Round(value, 4, MidpointRounding.AwayFromZero);
}
