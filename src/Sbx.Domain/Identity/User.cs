namespace Sbx.Domain.Identity;

public sealed class User
{
    public int Id { get; init; }
    public int TenantId { get; init; }
    public int IdTienda { get; init; }
    public string UserName { get; init; } = string.Empty;
    public string PasswordHash { get; init; } = string.Empty;
    public int? IdRole { get; init; }
    public bool IsAdmin { get; init; }
    public bool IsPlatformAdmin { get; init; }
    public bool TenantActive { get; init; } = true;
    public bool Active { get; init; }
    public string? Email { get; init; }
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;

    public string FullName => string.Join(' ', new[] { FirstName, LastName }
        .Where(part => !string.IsNullOrWhiteSpace(part)));
}
