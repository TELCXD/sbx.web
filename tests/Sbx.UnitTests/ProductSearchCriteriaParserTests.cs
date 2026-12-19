using Sbx.Application.Catalog;

namespace Sbx.UnitTests;

public class ProductSearchCriteriaParserTests
{
    [Fact]
    public void Parse_DefaultNumericTerm_AllowsTextAndIdFallback()
    {
        var criteria = ProductSearchCriteriaParser.Parse(" 7199 ");

        Assert.Equal("7199", criteria.TextTerm);
        Assert.Equal(7199, criteria.IdTerm);
        Assert.False(criteria.IsExplicitId);
        Assert.True(criteria.HasTerm);
        Assert.False(criteria.IsInvalid);
    }

    [Fact]
    public void Parse_DefaultExplicitId_ReturnsOnlyIdSearch()
    {
        var criteria = ProductSearchCriteriaParser.Parse("#7199");

        Assert.Null(criteria.TextTerm);
        Assert.Equal(7199, criteria.IdTerm);
        Assert.True(criteria.IsExplicitId);
        Assert.True(criteria.HasTerm);
        Assert.False(criteria.IsInvalid);
    }

    [Fact]
    public void Parse_DefaultInvalidExplicitId_IsInvalid()
    {
        var criteria = ProductSearchCriteriaParser.Parse("#ABC");

        Assert.True(criteria.IsInvalid);
        Assert.True(criteria.HasTerm);
        Assert.Null(criteria.IdTerm);
    }

    [Fact]
    public void Parse_EmptyTerm_HasNoSearchFilter()
    {
        var criteria = ProductSearchCriteriaParser.Parse("   ");

        Assert.Null(criteria.TextTerm);
        Assert.Null(criteria.IdTerm);
        Assert.False(criteria.HasTerm);
        Assert.False(criteria.IsInvalid);
    }

    [Theory]
    [InlineData("10412")]
    [InlineData("#10412")]
    public void Parse_IdMode_AcceptsIdWithOrWithoutHash(string term)
    {
        var criteria = ProductSearchCriteriaParser.Parse(term, ProductSearchMode.Id);

        Assert.Null(criteria.TextTerm);
        Assert.Equal(10412, criteria.IdTerm);
        Assert.True(criteria.IsExplicitId);
        Assert.True(criteria.HasTerm);
        Assert.False(criteria.IsInvalid);
    }

    [Fact]
    public void Parse_IdModeNonNumeric_IsInvalid()
    {
        var criteria = ProductSearchCriteriaParser.Parse("SKU-1", ProductSearchMode.Id);

        Assert.True(criteria.IsInvalid);
        Assert.True(criteria.HasTerm);
    }

    [Theory]
    [InlineData(ProductSearchMode.Barcode, "750123")]
    [InlineData(ProductSearchMode.Sku, "750123")]
    public void Parse_RestrictedModes_KeepTermAsTextWithoutIdFallback(
        ProductSearchMode mode,
        string term)
    {
        var criteria = ProductSearchCriteriaParser.Parse(term, mode);

        Assert.Equal(term, criteria.TextTerm);
        Assert.Null(criteria.IdTerm);
        Assert.False(criteria.IsExplicitId);
        Assert.False(criteria.IsInvalid);
    }

    [Fact]
    public void Parse_IdModeWithEmptyTerm_HasNoFilter()
    {
        var criteria = ProductSearchCriteriaParser.Parse(null, ProductSearchMode.Id);

        Assert.False(criteria.HasTerm);
        Assert.False(criteria.IsInvalid);
        Assert.Null(criteria.IdTerm);
    }
}
