using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Configuration;

public sealed class RolePermissionsRepository(IDbSession session) : IRolePermissionsRepository
{
    public async Task<IReadOnlyList<MenuPermissionItem>> GetMenusAsync(
        int idRole,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                m.IdMenu AS MenuId,
                ISNULL(m.MenuName, N'') AS MenuName,
                ISNULL(m.MenuURL, N'') AS MenuUrl,
                ISNULL(rm.ToRead, 0) AS CanRead,
                ISNULL(rm.ToCreate, 0) AS CanCreate,
                ISNULL(rm.ToUpdate, 0) AS CanUpdate,
                ISNULL(rm.ToDelete, 0) AS CanDelete
            FROM dbo.T_Menu m
            LEFT JOIN dbo.TR_Role_Menu rm
                ON rm.IdMenu = m.IdMenu
               AND rm.IdRole = @idRole
               AND rm.TenantId = @TenantId
               AND rm.Active = 1
            WHERE m.Active = 1
            ORDER BY m.OrderNumber, m.IdMenu;
            """;

        await session.OpenAsync(cancellationToken);
        var items = await session.Connection.QueryAsync<MenuPermissionItem>(
            session.Command(sql, new { idRole }, cancellationToken));
        return items.ToList();
    }

    public async Task<bool> RoleExistsAsync(int idRole, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM dbo.T_Role
                WHERE TenantId = @TenantId
                  AND IdRole = @idRole
            ) THEN 1 ELSE 0 END AS BIT);
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { idRole }, cancellationToken));
    }

    public async Task SaveAsync(
        RolePermissionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.TR_Role_Menu
            SET ToRead = @CanRead,
                ToCreate = @CanCreate,
                ToUpdate = @CanUpdate,
                ToDelete = @CanDelete,
                Active = 1,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdRole = @IdRole
              AND IdMenu = @MenuId;

            IF @@ROWCOUNT = 0
            BEGIN
                INSERT INTO dbo.TR_Role_Menu
                    (TenantId, IdRole, IdMenu, ToRead, ToCreate, ToUpdate, ToDelete,
                     Active, CreationDate, IdUserAction)
                VALUES
                    (@TenantId, @IdRole, @MenuId, @CanRead, @CanCreate, @CanUpdate, @CanDelete,
                     1, @Now, @IdUserAction);
            END
            """;

        await session.OpenAsync(cancellationToken);
        foreach (var permission in request.Permissions)
        {
            await session.Connection.ExecuteAsync(session.Command(sql, new
            {
                request.IdRole,
                permission.MenuId,
                permission.CanRead,
                permission.CanCreate,
                permission.CanUpdate,
                permission.CanDelete,
                Now = now,
                IdUserAction = idUserAction
            }, cancellationToken));
        }
    }
}
