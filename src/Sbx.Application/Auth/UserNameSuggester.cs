using System.Globalization;
using System.Text;

namespace Sbx.Application.Auth;

public static class UserNameSuggester
{
    private const int MaxBaseLength = 28;
    private const int SuffixRange = 10_000;

    public static string Suggest(string? source, int? suffix = null)
    {
        var baseName = Normalize(source);
        var value = (suffix ?? Random.Shared.Next(0, SuffixRange)) % SuffixRange;
        if (value < 0)
        {
            value += SuffixRange;
        }

        return baseName + value.ToString("0000", CultureInfo.InvariantCulture);
    }

    private static string Normalize(string? source)
    {
        if (string.IsNullOrWhiteSpace(source))
        {
            return "empresa";
        }

        var decomposed = source.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(MaxBaseLength);

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            var normalized = char.ToLowerInvariant(character);
            if (normalized is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                builder.Append(normalized);
                if (builder.Length == MaxBaseLength)
                {
                    break;
                }
            }
        }

        return builder.Length == 0 ? "empresa" : builder.ToString();
    }
}
