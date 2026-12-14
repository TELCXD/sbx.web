namespace Sbx.Application.Catalog;

public static class ProductSearchPreference
{
    public const string ParameterName = "Buscar en venta por";
    public const string ByName = "Nombre";
    public const string ByBarcode = "Código de barras";

    public static bool IsBarcode(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return false;
        }

        var normalized = value.Trim();
        return normalized.Equals(ByBarcode, StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("Codigo de barras", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("CODIGO_BARRAS", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("Barcode", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("Código", StringComparison.OrdinalIgnoreCase)
               || normalized.Equals("Codigo", StringComparison.OrdinalIgnoreCase);
    }
}
