using Sbx.Infrastructure.Identity;

namespace Sbx.IntegrationTests;

public class PasswordHasherTests
{
    [Fact]
    public void HashAndVerify_RoundTrips()
    {
        var hasher = new PasswordHasher();

        var hash = hasher.Hash("ClaveSegura123!");

        Assert.NotEqual("ClaveSegura123!", hash);
        Assert.True(hasher.Verify(hash, "ClaveSegura123!"));
        Assert.False(hasher.Verify(hash, "ClaveIncorrecta"));
    }

    [Fact]
    public void Verify_ReturnsFalseForInvalidHash()
    {
        var hasher = new PasswordHasher();

        Assert.False(hasher.Verify("hash-invalido", "clave"));
    }
}
