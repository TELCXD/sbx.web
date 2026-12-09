using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Configuration;

public sealed class PermisosRepository(IDbSession session) : IPermisosRepository
{
    public async Task<IReadOnlyList<MenuPermissionItem>> GetMenusAsync(
        int idUser,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                m.IdMenu AS MenuId,
                ISNULL(m.MenuName, N'') AS MenuName,
                ISNULL(m.MenuURL, N'') AS MenuUrl,
                ISNULL(um.ToRead, 0) AS CanRead,
                ISNULL(um.ToCreate, 0) AS CanCreate,
                ISNULL(um.ToUpdate, 0) AS CanUpdate,
                ISNULL(um.ToDelete, 0) AS CanDelete
            FROM dbo.T_Menu m
            LEFT JOIN dbo.TR_User_Menu um
                ON um.IdMenu = m.IdMenu
               AND um.IdUser = @idUser
               AND um.TenantId = @TenantId
               AND um.Active = 1
            WHERE m.Active = 1
            ORDER BY m.OrderNumber, m.IdMenu;
            """;

        await session.OpenAsync(cancellationToken);
        var items = await session.Connection.QueryAsync<MenuPermissionItem>(
            session.Command(sql, new { idUser }, cancellationToken));
        return items.ToList();
    }

    public async Task<bool> UserExistsAsync(int idUser, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(COUNT(*) AS BIT)
            FROM dbo.T_User
            WHERE TenantId = @TenantId
              AND IdUser = @idUser
              AND Active = 1;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { idUser }, cancellationToken));
    }

    public async Task SaveAsync(
        PermissionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.TR_User_Menu
            SET ToRead = @CanRead,
                ToCreate = @CanCreate,
                ToUpdate = @CanUpdate,
                ToDelete = @CanDelete,
                Active = 1,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdUser = @IdUser
              AND IdMenu = @MenuId;

            IF @@ROWCOUNT = 0
            BEGIN
                INSERT INTO dbo.TR_User_Menu
                    (IdMenu, IdUser, ToRead, ToCreate, ToUpdate, ToDelete,
                     Active, CreationDate, IdUserAction, TenantId)
                VALUES
                    (@MenuId, @IdUser, @CanRead, @CanCreate, @CanUpdate, @CanDelete,
                     1, @Now, @IdUserAction, @TenantId);
            END
            """;

        await session.OpenAsync(cancellationToken);
        foreach (var permission in request.Permissions)
        {
            await session.Connection.ExecuteAsync(session.Command(sql, new
            {
                permission.MenuId,
                IdUser = request.IdUser,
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
