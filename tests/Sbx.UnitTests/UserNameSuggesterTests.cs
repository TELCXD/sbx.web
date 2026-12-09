using Sbx.Application.Auth;

namespace Sbx.UnitTests;

public class UserNameSuggesterTests
{
    [Fact]
    public void Suggest_NormalizesNameAndAppendsSuffix()
    {
        var result = UserNameSuggester.Suggest("Distribuidora La 45", 4821);

        Assert.Equal("distribuidorala454821", result);
    }

    [Fact]
    public void Suggest_RemovesDiacriticsAndSymbols()
    {
        var result = UserNameSuggester.Suggest("José & Cía.", 1374);

        Assert.Equal("josecia1374", result);
    }

    [Fact]
    public void Suggest_FallsBackToEmpresa()
    {
        Assert.Equal("empresa9052", UserNameSuggester.Suggest("!!!", 9052));
        Assert.Equal("empresa0001", UserNameSuggester.Suggest(null, 1));
        Assert.Equal("empresa0000", UserNameSuggester.Suggest("   ", 0));
    }

    [Fact]
    public void Suggest_TruncatesLongNames()
    {
        var result = UserNameSuggester.Suggest(new string('a', 100), 1111);

        Assert.Equal(new string('a', 28) + "1111", result);
        Assert.True(result.Length <= 50);
    }

    [Fact]
    public void Suggest_GeneratesFourDigitSuffix()
    {
        var result = UserNameSuggester.Suggest("Empresa");

        Assert.Matches("^empresa[0-9]{4}$", result);
    }
}
