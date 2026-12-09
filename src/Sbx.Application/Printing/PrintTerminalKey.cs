using System.Security.Cryptography;
using System.Text;

namespace Sbx.Application.Printing;

public static class PrintTerminalKey
{
    public const int KeyBytes = 24;

    public static string Generate()
        => Convert.ToHexString(RandomNumberGenerator.GetBytes(KeyBytes));

    public static string Hash(string apiKey)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(apiKey);
        var bytes = Encoding.UTF8.GetBytes(apiKey.Trim());
        return Convert.ToHexString(SHA256.HashData(bytes));
    }
}
