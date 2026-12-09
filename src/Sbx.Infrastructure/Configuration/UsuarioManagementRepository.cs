using Dapper;
using Microsoft.Data.SqlClient;
using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Domain.Identity;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Configuration;

public sealed class UsuarioManagementRepository(IDbSession session) : IUsuarioManagementRepository
{
    public async Task<IReadOnlyList<User>> ListAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                IdUser AS Id,
                TenantId,
                IdTienda,
                ISNULL(UserName, N'') AS UserName,
                ISNULL(Password, N'') AS PasswordHash,
                IdRole,
                ISNULL(Active, 0) AS Active,
                Email,
                ISNULL(Name, N'') AS FirstName,
                ISNULL(LastName, N'') AS LastName
            FROM dbo.T_User
            WHERE TenantId = @TenantId
            ORDER BY UserName, IdUser;
            """;

        await session.OpenAsync(cancellationToken);
        var items = await session.Connection.QueryAsync<User>(
            session.Command(sql, null, cancellationToken));
        return items.ToList();
    }

    public async Task<int> CreateAsync(
        UsuarioWriteRequest request,
        string passwordHash,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_User
                (TenantId, IdTienda, UserName, Password, Name, LastName, Email,
                 IdRole, Active, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, @UserName, @PasswordHash, @FirstName, @LastName, @Email,
                 @IdRole, @Active, @Now, @IdUserAction);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var parameters = new
        {
            request.IdTienda,
            request.UserName,
            PasswordHash = passwordHash,
            request.FirstName,
            request.LastName,
            request.Email,
            request.IdRole,
            request.Active,
            Now = now,
            IdUserAction = idUserAction
        };

        await session.OpenAsync(cancellationToken);
        await EnsureNoConflictAsync(request.UserName, request.Email, null, cancellationToken);
        try
        {
            return await session.Connection.QuerySingleAsync<int>(
                session.Command(sql, parameters, cancellationToken));
        }
        catch (SqlException exception) when (IsDuplicateKey(exception))
        {
            throw new UserConflictException(
                UserConflictField.Other,
                "No se pudo guardar: el usuario o el correo ya están en uso.",
                exception);
        }
    }

    public async Task<bool> UpdateAsync(
        int id,
        UsuarioWriteRequest request,
        string? passwordHash,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_User
            SET IdTienda = @IdTienda,
                UserName = @UserName,
                Password = ISNULL(@PasswordHash, Password),
                Name = @FirstName,
                LastName = @LastName,
                Email = @Email,
                IdRole = @IdRole,
                Active = @Active,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId AND IdUser = @id;
            """;

        var parameters = new
        {
            id,
            request.IdTienda,
            request.UserName,
            PasswordHash = passwordHash,
            request.FirstName,
            request.LastName,
            request.Email,
            request.IdRole,
            request.Active,
            Now = now,
            IdUserAction = idUserAction
        };

        await session.OpenAsync(cancellationToken);
        await EnsureNoConflictAsync(request.UserName, request.Email, id, cancellationToken);
        try
        {
            return await session.Connection.ExecuteAsync(
                session.Command(sql, parameters, cancellationToken)) == 1;
        }
        catch (SqlException exception) when (IsDuplicateKey(exception))
        {
            throw new UserConflictException(
                UserConflictField.Other,
                "No se pudo guardar: el usuario o el correo ya están en uso.",
                exception);
        }
    }

    public async Task<bool> DeactivateAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_User
            SET Active = 0,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdUser = @id
              AND Active = 1;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.ExecuteAsync(session.Command(
            sql,
            new { id, Now = now, IdUserAction = idUserAction },
            cancellationToken)) == 1;
    }

    private async Task EnsureNoConflictAsync(
        string userName,
        string? email,
        int? exceptId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                CAST(CASE WHEN EXISTS (
                    SELECT 1
                    FROM dbo.T_User
                    WHERE UserName = @UserName
                      AND (@ExceptId IS NULL OR IdUser <> @ExceptId)
                ) THEN 1 ELSE 0 END AS BIT) AS UserNameExists,
                CAST(CASE WHEN @Email IS NOT NULL AND EXISTS (
                    SELECT 1
                    FROM dbo.T_User
                    WHERE Email = @Email
                      AND (@ExceptId IS NULL OR IdUser <> @ExceptId)
                ) THEN 1 ELSE 0 END AS BIT) AS EmailExists,
                CAST(CASE WHEN @Email IS NOT NULL AND EXISTS (
                    SELECT 1
                    FROM dbo.T_User
                    WHERE UserName = @Email
                      AND (@ExceptId IS NULL OR IdUser <> @ExceptId)
                ) THEN 1 ELSE 0 END AS BIT) AS EmailMatchesUserName,
                CAST(CASE WHEN EXISTS (
                    SELECT 1
                    FROM dbo.T_User
                    WHERE Email = @UserName
                      AND (@ExceptId IS NULL OR IdUser <> @ExceptId)
                ) THEN 1 ELSE 0 END AS BIT) AS UserNameMatchesEmail;
            """;

        await session.OpenAsync(cancellationToken);
        var conflict = await session.Connection.QuerySingleAsync<UserConflictRow>(
            session.Command(
                sql,
                new { UserName = userName, Email = email, ExceptId = exceptId },
                cancellationToken));

        if (conflict.UserNameExists)
        {
            throw new UserConflictException(
                UserConflictField.UserName,
                "El nombre de usuario no está disponible. Elija otro.");
        }

        if (conflict.EmailExists)
        {
            throw new UserConflictException(
                UserConflictField.Email,
                "El correo no está disponible. Elija otro.");
        }

        if (conflict.UserNameMatchesEmail)
        {
            throw new UserConflictException(
                UserConflictField.UserName,
                "El nombre de usuario no se puede usar porque coincide con el correo de otro usuario. Elija otro.");
        }

        if (conflict.EmailMatchesUserName)
        {
            throw new UserConflictException(
                UserConflictField.Email,
                "El correo no se puede usar porque coincide con el nombre de usuario de otro usuario. Elija otro.");
        }
    }

    private sealed class UserConflictRow
    {
        public bool UserNameExists { get; set; }
        public bool EmailExists { get; set; }
        public bool EmailMatchesUserName { get; set; }
        public bool UserNameMatchesEmail { get; set; }
    }

    private static bool IsDuplicateKey(SqlException exception)
        => exception.Number is 2601 or 2627;
}
