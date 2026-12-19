using System.Globalization;

namespace Sbx.Application.Catalog;

public enum ProductSearchMode
{
    Default,
    Barcode,
    Sku,
    Id
}

public sealed record ProductSearchCriteria(
    string? TextTerm,
    int? IdTerm,
    bool IsExplicitId,
    bool HasTerm,
    bool IsInvalid);

public static class ProductSearchCriteriaParser
{
    public static ProductSearchCriteria Parse(
        string? term,
        ProductSearchMode mode = ProductSearchMode.Default)
    {
        var value = string.IsNullOrWhiteSpace(term) ? null : term.Trim();
        if (value is null)
        {
            return new ProductSearchCriteria(null, null, false, false, false);
        }

        if (mode == ProductSearchMode.Id)
        {
            var candidate = value.StartsWith('#') ? value[1..] : value;
            if (TryParseId(candidate, out var explicitId))
            {
                return new ProductSearchCriteria(null, explicitId, true, true, false);
            }

            return new ProductSearchCriteria(null, null, true, true, true);
        }

        if (mode == ProductSearchMode.Default && value.StartsWith('#'))
        {
            if (TryParseId(value[1..], out var explicitId))
            {
                return new ProductSearchCriteria(null, explicitId, true, true, false);
            }

            return new ProductSearchCriteria(null, null, true, true, true);
        }

        int? idTerm = null;
        if (mode == ProductSearchMode.Default && TryParseId(value, out var parsedId))
        {
            idTerm = parsedId;
        }

        return new ProductSearchCriteria(value, idTerm, false, true, false);
    }

    private static bool TryParseId(string value, out int id)
        => int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;
}
