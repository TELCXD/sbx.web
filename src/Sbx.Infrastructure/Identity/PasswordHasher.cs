using Isopoh.Cryptography.Argon2;
using Sbx.Application.Abstractions;

namespace Sbx.Infrastructure.Identity;

public sealed class PasswordHasher : IPasswordHasher
{
    public string Hash(string password)
        => Argon2.Hash(
            password,
            timeCost: 3,
            memoryCost: 65536,
            parallelism: 1,
            type: Argon2Type.HybridAddressing,
            hashLength: 32);

    public bool Verify(string encodedHash, string password)
    {
        if (string.IsNullOrWhiteSpace(encodedHash) || string.IsNullOrEmpty(password))
        {
            return false;
        }

        try
        {
            return Argon2.Verify(encodedHash, password);
        }
        catch (FormatException)
        {
            return false;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}
