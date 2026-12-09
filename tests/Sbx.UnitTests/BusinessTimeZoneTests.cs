using Sbx.Application.Abstractions;

namespace Sbx.UnitTests;

public class BusinessTimeZoneTests
{
    [Fact]
    public void Resolve_WithBogotaId_UsesUtcMinusFive()
    {
        var zone = BusinessTimeZone.Resolve(BusinessTimeZone.DefaultId);

        Assert.Equal(TimeSpan.FromHours(-5), zone.BaseUtcOffset);
    }

    [Fact]
    public void Resolve_WithWindowsId_UsesUtcMinusFive()
    {
        var zone = BusinessTimeZone.Resolve("SA Pacific Standard Time");

        Assert.Equal(TimeSpan.FromHours(-5), zone.BaseUtcOffset);
    }

    [Fact]
    public void Resolve_WithInvalidId_Throws()
        => Assert.Throws<InvalidOperationException>(() => BusinessTimeZone.Resolve("Marte/Base"));
}
