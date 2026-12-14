using Sbx.Application.Catalog;

namespace Sbx.UnitTests;

public sealed class ProductSearchPreferenceTests
{
    [Theory]
    [InlineData("Código de barras", true)]
    [InlineData("Codigo de barras", true)]
    [InlineData("CODIGO_BARRAS", true)]
    [InlineData("Barcode", true)]
    [InlineData("Código", true)]
    [InlineData("Nombre", false)]
    [InlineData("Id", false)]
    [InlineData(null, false)]
    [InlineData("", false)]
    public void IsBarcode_MapsConfiguredValues(string? value, bool expected)
    {
        Assert.Equal(expected, ProductSearchPreference.IsBarcode(value));
    }
}
