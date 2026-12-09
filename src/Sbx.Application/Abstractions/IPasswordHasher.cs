namespace Sbx.Application.Abstractions;

public interface IPasswordHasher
{
    string Hash(string password);
    bool Verify(string encodedHash, string password);
}
