using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Auth;
using Sbx.Domain.Identity;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Identity;

public sealed class UserRepository(IDbSession session) : IUserRepository
{
    public async Task<User?> GetByUserNameAsync(string userName, CancellationToken cancellationToken)
    {
        const string baseSql = """
            SELECT TOP (1)
                u.IdUser AS Id,
                ISNULL(u.TenantId, 0) AS TenantId,
                ISNULL(u.IdTienda, 0) AS IdTienda,
                ISNULL(u.UserName, N'') AS UserName,
                ISNULL(u.Password, N'') AS PasswordHash,
                u.IdRole,
                CAST(ISNULL(p.Administrador, 0) AS BIT) AS IsAdmin,
                ISNULL(u.IsPlatformAdmin, 0) AS IsPlatformAdmin,
                CAST(ISNULL(t.Activo, 0) AS BIT) AS TenantActive,
                ISNULL(u.Active, 0) AS Active,
                u.Email,
                ISNULL(u.Name, N'') AS FirstName,
                ISNULL(u.LastName, N'') AS LastName
            FROM dbo.T_User u
            LEFT JOIN dbo.T_Tenant t
                ON t.TenantId = u.TenantId
            LEFT JOIN dbo.T_Role r
                ON r.IdRole = u.IdRole
               AND r.TenantId = u.TenantId
            LEFT JOIN dbo.T_Profile p
                ON p.IdProfile = r.IdProfile
            """;

        // El identificador se interpreta primero como nombre de usuario.
        // Solo si no existe, se busca como correo electrónico.
        var byUserName = await session.Connection.QuerySingleOrDefaultAsync<User>(
            session.Command(
                baseSql + " WHERE u.UserName = @userName",
                new { userName },
                cancellationToken));

        if (byUserName is not null)
        {
            return byUserName;
        }

        return await session.Connection.QuerySingleOrDefaultAsync<User>(
            session.Command(
                baseSql + " WHERE u.Email = @userName",
                new { userName },
                cancellationToken));
    }

    public async Task<IReadOnlyList<Permission>> GetPermissionsAsync(
        int userId,
        bool isAdmin,
        CancellationToken cancellationToken)
    {
        const string userSql = """
            SELECT
                m.IdMenu AS MenuId,
                ISNULL(m.MenuName, N'') AS MenuName,
                ISNULL(m.MenuURL, N'') AS MenuUrl,
                CAST(CASE WHEN ISNULL(rp.ToRead, 0) = 1 OR ISNULL(up.ToRead, 0) = 1 THEN 1 ELSE 0 END AS BIT) AS CanRead,
                CAST(CASE WHEN ISNULL(rp.ToCreate, 0) = 1 OR ISNULL(up.ToCreate, 0) = 1 THEN 1 ELSE 0 END AS BIT) AS CanCreate,
                CAST(CASE WHEN ISNULL(rp.ToUpdate, 0) = 1 OR ISNULL(up.ToUpdate, 0) = 1 THEN 1 ELSE 0 END AS BIT) AS CanUpdate,
                CAST(CASE WHEN ISNULL(rp.ToDelete, 0) = 1 OR ISNULL(up.ToDelete, 0) = 1 THEN 1 ELSE 0 END AS BIT) AS CanDelete
            FROM dbo.T_Menu m
            INNER JOIN dbo.T_User u
                ON u.IdUser = @userId
            LEFT JOIN dbo.T_Role r
                ON r.IdRole = u.IdRole
               AND r.TenantId = u.TenantId
               AND r.Active = 1
            LEFT JOIN dbo.TR_Role_Menu rp
                ON rp.IdMenu = m.IdMenu
               AND rp.IdRole = r.IdRole
               AND rp.TenantId = u.TenantId
               AND rp.Active = 1
            LEFT JOIN dbo.TR_User_Menu up
                ON up.IdMenu = m.IdMenu
               AND up.IdUser = u.IdUser
               AND up.TenantId = u.TenantId
               AND up.Active = 1
            WHERE m.Active = 1
            ORDER BY m.OrderNumber, m.IdMenu
            """;

        const string adminSql = """
            SELECT
                m.IdMenu AS MenuId,
                ISNULL(m.MenuName, N'') AS MenuName,
                ISNULL(m.MenuURL, N'') AS MenuUrl,
                CAST(1 AS BIT) AS CanRead,
                CAST(1 AS BIT) AS CanCreate,
                CAST(1 AS BIT) AS CanUpdate,
                CAST(1 AS BIT) AS CanDelete
            FROM dbo.T_Menu m
            WHERE m.Active = 1
            ORDER BY m.OrderNumber, m.IdMenu
            """;

        var permissions = await session.Connection.QueryAsync<Permission>(
            session.Command(isAdmin ? adminSql : userSql, new { userId }, cancellationToken));
        return permissions.ToList();
    }
}
