namespace Sbx.Application.Platform;

public enum TenantAdminConflictField
{
    Tenant,
    UserName,
    Email
}

public sealed class TenantAdminConflictException(
    TenantAdminConflictField field,
    string message) : Exception(message)
{
    public TenantAdminConflictField Field { get; } = field;
}
