namespace Sbx.Application.Abstractions;

public interface ICurrentUser
{
    int? UserId { get; }
    int? TenantId { get; }
    string UserName { get; }
    int? IdTienda { get; }
    bool IsAdmin { get; }

    bool HasPermission(string menuUrl, string action);

    void Set(int userId, int tenantId, string userName, int idTienda);
    void SetAuthorization(bool isAdmin, IEnumerable<string> permissions);
    void Clear();
}
