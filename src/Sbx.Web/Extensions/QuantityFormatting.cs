using System.Globalization;

namespace Sbx.Web.Extensions;

public static class QuantityFormatting
{
    private static readonly CultureInfo Culture = CultureInfo.GetCultureInfo("es-CO");

    public static string Format(decimal value) => value.ToString("0.####", Culture);

    public static string BaseSuffix(decimal baseQuantity) => $" ({Format(baseQuantity)} base)";

    public static string PresentationSuffix(string? presentationName)
        => string.IsNullOrWhiteSpace(presentationName)
            ? string.Empty
            : $" ({presentationName.Trim()})";
}
