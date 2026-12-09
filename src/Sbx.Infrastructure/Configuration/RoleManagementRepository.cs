using Dapper;
using Microsoft.Data.SqlClient;
using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Configuration;

public sealed class RoleManagementRepository(IDbSession session) : IRoleManagementRepository
{
    public async Task<IReadOnlyList<RoleItem>> ListAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                r.IdRole AS Id,
                ISNULL(r.NameRole, N'') AS Name,
                ISNULL(r.IdProfile, 0) AS IdProfile,
                ISNULL(p.NameProfile, N'') AS ProfileName,
                CAST(ISNULL(p.Administrador, 0) AS BIT) AS IsAdministrator,
                ISNULL(r.Active, 0) AS Active,
                (
                    SELECT COUNT(*)
                    FROM dbo.T_User u
                    WHERE u.TenantId = r.TenantId
                      AND u.IdRole = r.IdRole
                ) AS UserCount
            FROM dbo.T_Role r
            LEFT JOIN dbo.T_Profile p
                ON p.IdProfile = r.IdProfile
            WHERE r.TenantId = @TenantId
            ORDER BY r.NameRole, r.IdRole;
            """;

        await session.OpenAsync(cancellationToken);
        var items = await session.Connection.QueryAsync<RoleItem>(
            session.Command(sql, null, cancellationToken));
        return items.ToList();
    }

    public async Task<RoleItem?> GetAsync(int id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                r.IdRole AS Id,
                ISNULL(r.NameRole, N'') AS Name,
                ISNULL(r.IdProfile, 0) AS IdProfile,
                ISNULL(p.NameProfile, N'') AS ProfileName,
                CAST(ISNULL(p.Administrador, 0) AS BIT) AS IsAdministrator,
                ISNULL(r.Active, 0) AS Active,
                (
                    SELECT COUNT(*)
                    FROM dbo.T_User u
                    WHERE u.TenantId = r.TenantId
                      AND u.IdRole = r.IdRole
                ) AS UserCount
            FROM dbo.T_Role r
            LEFT JOIN dbo.T_Profile p
                ON p.IdProfile = r.IdProfile
            WHERE r.TenantId = @TenantId
              AND r.IdRole = @id;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleOrDefaultAsync<RoleItem>(
            session.Command(sql, new { id }, cancellationToken));
    }

    public async Task<bool> ExistsAsync(
        string name,
        int? exceptId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS (
                SELECT 1
                FROM dbo.T_Role
                WHERE TenantId = @TenantId
                  AND NameRole = @Name
                  AND (@ExceptId IS NULL OR IdRole <> @ExceptId)
            ) THEN 1 ELSE 0 END AS BIT);
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { Name = name, ExceptId = exceptId }, cancellationToken));
    }

    public async Task<bool?> GetProfileAdministratorAsync(
        int idProfile,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT ISNULL(Administrador, 0)
            FROM dbo.T_Profile
            WHERE IdProfile = @IdProfile
              AND Active = 1;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleOrDefaultAsync<bool?>(
            session.Command(sql, new { IdProfile = idProfile }, cancellationToken));
    }

    public async Task<int> CreateAsync(
        RoleWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_Role
                (TenantId, NameRole, IdProfile, Active, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @Name, @IdProfile, @Active, @Now, @IdUserAction);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        await session.OpenAsync(cancellationToken);
        try
        {
            return await session.Connection.QuerySingleAsync<int>(
                session.Command(sql, new
                {
                    request.Name,
                    request.IdProfile,
                    request.Active,
                    Now = now,
                    IdUserAction = idUserAction
                }, cancellationToken));
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            throw new InvalidOperationException("Ya existe un rol con ese nombre.", exception);
        }
    }

    public async Task<bool> UpdateAsync(
        int id,
        RoleWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Role
            SET NameRole = @Name,
                IdProfile = @IdProfile,
                Active = @Active,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdRole = @id;
            """;

        await session.OpenAsync(cancellationToken);
        try
        {
            return await session.Connection.ExecuteAsync(
                session.Command(sql, new
                {
                    id,
                    request.Name,
                    request.IdProfile,
                    request.Active,
                    Now = now,
                    IdUserAction = idUserAction
                }, cancellationToken)) == 1;
        }
        catch (SqlException exception) when (exception.Number is 2601 or 2627)
        {
            throw new InvalidOperationException("Ya existe un rol con ese nombre.", exception);
        }
    }

    public async Task<bool> DeactivateAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Role
            SET Active = 0,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdRole = @id
              AND Active = 1;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.ExecuteAsync(
            session.Command(sql, new { id, Now = now, IdUserAction = idUserAction }, cancellationToken)) == 1;
    }

    public async Task<int> CountUsersAsync(int id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM dbo.T_User
            WHERE TenantId = @TenantId
              AND IdRole = @id;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { id }, cancellationToken));
    }

    public async Task<int> CountActiveUsersAsync(int id, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM dbo.T_User
            WHERE TenantId = @TenantId
              AND IdRole = @id
              AND Active = 1;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { id }, cancellationToken));
    }

    public async Task<int> CountOtherAdministratorRolesAsync(
        int id,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(DISTINCT r.IdRole)
            FROM dbo.T_Role r
            INNER JOIN dbo.T_Profile p
                ON p.IdProfile = r.IdProfile
            INNER JOIN dbo.T_User u
                ON u.TenantId = r.TenantId
               AND u.IdRole = r.IdRole
               AND u.Active = 1
            WHERE r.TenantId = @TenantId
              AND r.IdRole <> @id
              AND r.Active = 1
              AND ISNULL(p.Administrador, 0) = 1;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { id }, cancellationToken));
    }
}
