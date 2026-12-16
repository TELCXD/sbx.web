using Sbx.Application.Catalog;

namespace Sbx.UnitTests;

public class ProductPresentationTreeCalculatorTests
{
    [Fact]
    public void Calculate_Chain_ComputesFactorsAndPrices()
    {
        var drafts = new List<ProductPresentationNodeDraft>
        {
            Node("caja", null, "Caja", null, 12000m, isPrincipal: true, order: 0),
            Node("sobre", "caja", "Sobre", 2m, 7000m, order: 1),
            Node("pastilla", "sobre", "Pastilla", 10m, 800m, isBase: true, order: 2)
        };

        var result = ProductPresentationTreeCalculator.Calculate(drafts);
        var factors = result.Nodes.ToDictionary(node => node.Draft.Key, node => node.FactorBase);

        Assert.Equal(20m, factors["caja"]);
        Assert.Equal(10m, factors["sobre"]);
        Assert.Equal(1m, factors["pastilla"]);
        Assert.Equal("pastilla", result.BaseKey);
        Assert.Equal("caja", result.PrincipalKey);
        Assert.Equal(800m, result.BasePrice);
        Assert.Equal(12000m, result.PrincipalPrice);
    }

    [Fact]
    public void Calculate_FourLevels_ComputesFactors()
    {
        var drafts = new List<ProductPresentationNodeDraft>
        {
            Node("bulto", null, "Bulto", null, 100000m, isPrincipal: true, order: 0),
            Node("caja", "bulto", "Caja", 3m, 40000m, order: 1),
            Node("paquete", "caja", "Paquete", 4m, 12000m, order: 2),
            Node("unidad", "paquete", "Unidad", 6m, 2000m, isBase: true, order: 3)
        };

        var result = ProductPresentationTreeCalculator.Calculate(drafts);
        var factors = result.Nodes.ToDictionary(node => node.Draft.Key, node => node.FactorBase);

        Assert.Equal(72m, factors["bulto"]);
        Assert.Equal(24m, factors["caja"]);
        Assert.Equal(6m, factors["paquete"]);
        Assert.Equal(1m, factors["unidad"]);
    }

    [Fact]
    public void Calculate_MultipleChildren_ComputesEachBranch()
    {
        var drafts = new List<ProductPresentationNodeDraft>
        {
            Node("caja", null, "Caja", null, 12000m, isPrincipal: true, order: 0),
            Node("sobre", "caja", "Sobre", 2m, 7000m, order: 1),
            Node("pastilla", "sobre", "Pastilla", 10m, 800m, isBase: true, order: 2),
            Node("manual", "caja", "Manual", 1m, 3000m, order: 3)
        };

        var result = ProductPresentationTreeCalculator.Calculate(drafts);
        var factors = result.Nodes.ToDictionary(node => node.Draft.Key, node => node.FactorBase);

        Assert.Equal(20m, factors["caja"]);
        Assert.Equal(10m, factors["sobre"]);
        Assert.Equal(1m, factors["pastilla"]);
        Assert.Equal(20m, factors["manual"]);
    }

    [Fact]
    public void Calculate_NewRootWrappingExistingBase_PreservesBaseAndComputesFactors()
    {
        var drafts = new List<ProductPresentationNodeDraft>
        {
            Node("caja", null, "Caja", null, 12000m, isPrincipal: true, order: 0),
            Node("unidad", "caja", "Unidad", 12m, 800m, isBase: true, order: 1, id: 42)
        };

        var result = ProductPresentationTreeCalculator.Calculate(drafts);
        var factors = result.Nodes.ToDictionary(node => node.Draft.Key, node => node.FactorBase);

        Assert.Equal(12m, factors["caja"]);
        Assert.Equal(1m, factors["unidad"]);
        Assert.Equal("unidad", result.BaseKey);
        Assert.Equal(42, result.BaseId);
        Assert.Equal("caja", result.PrincipalKey);
        Assert.Null(result.PrincipalId);
        Assert.Equal(800m, result.BasePrice);
        Assert.Equal(12000m, result.PrincipalPrice);
    }

    [Fact]
    public void Calculate_RejectsMultipleBases()
    {
        var drafts = new List<ProductPresentationNodeDraft>
        {
            Node("caja", null, "Caja", null, 12000m, isPrincipal: true, order: 0),
            Node("sobre", "caja", "Sobre", 2m, 7000m, isBase: true, order: 1),
            Node("pastilla", "sobre", "Pastilla", 10m, 800m, isBase: true, order: 2)
        };

        Assert.Throws<ArgumentException>(() => ProductPresentationTreeCalculator.Calculate(drafts));
    }

    [Fact]
    public void Calculate_RejectsBaseWithChildren()
    {
        var drafts = new List<ProductPresentationNodeDraft>
        {
            Node("caja", null, "Caja", null, 12000m, isPrincipal: true, order: 0),
            Node("sobre", "caja", "Sobre", 2m, 7000m, isBase: true, order: 1),
            Node("pastilla", "sobre", "Pastilla", 10m, 800m, order: 2)
        };

        Assert.Throws<ArgumentException>(() => ProductPresentationTreeCalculator.Calculate(drafts));
    }

    [Fact]
    public void Calculate_RejectsMultipleRoots()
    {
        var drafts = new List<ProductPresentationNodeDraft>
        {
            Node("caja", null, "Caja", null, 12000m, isPrincipal: true, order: 0),
            Node("sobre", null, "Sobre", 2m, 7000m, isBase: true, order: 1)
        };

        Assert.Throws<ArgumentException>(() => ProductPresentationTreeCalculator.Calculate(drafts));
    }

    [Fact]
    public void Calculate_RejectsZeroQuantity()
    {
        var drafts = new List<ProductPresentationNodeDraft>
        {
            Node("caja", null, "Caja", null, 12000m, isPrincipal: true, order: 0),
            Node("sobre", "caja", "Sobre", 0m, 7000m, isBase: true, order: 1)
        };

        Assert.Throws<ArgumentException>(() => ProductPresentationTreeCalculator.Calculate(drafts));
    }

    private static ProductPresentationNodeDraft Node(
        string key,
        string? parentKey,
        string name,
        decimal? quantity,
        decimal price,
        bool isBase = false,
        bool isPrincipal = false,
        int order = 0,
        int? id = null)
        => new(
            key,
            parentKey,
            id,
            name,
            quantity,
            price,
            null,
            false,
            isBase,
            isPrincipal,
            order);
}
