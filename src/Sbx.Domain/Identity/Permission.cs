namespace Sbx.Domain.Identity;

public sealed record Permission(
    int MenuId,
    string MenuName,
    string MenuUrl,
    bool CanRead,
    bool CanCreate,
    bool CanUpdate,
    bool CanDelete);
