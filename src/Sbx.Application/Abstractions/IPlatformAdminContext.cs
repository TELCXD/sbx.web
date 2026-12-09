namespace Sbx.Application.Abstractions;

public interface IPlatformAdminContext
{
    bool IsPlatformAdmin { get; }

    void SetPlatformAdmin(bool isPlatformAdmin);
}
