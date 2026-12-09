using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Domain.Configuration;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Configuration;

public sealed class ParametroRepository(IDbSession session) : IParametroRepository
{
    public async Task<IReadOnlyList<Parametro>> ListAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdParametro AS Id, Nombre, Value
            FROM dbo.T_Parametros
            WHERE TenantId = @TenantId
            ORDER BY IdParametro;
            """;

        await session.OpenAsync(cancellationToken);
        var items = await session.Connection.QueryAsync<Parametro>(
            session.Command(sql, null, cancellationToken));
        return items.ToList();
    }

    public async Task<string?> GetValueAsync(string nombre, CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP(1) Value
            FROM dbo.T_Parametros
            WHERE TenantId = @TenantId
              AND Nombre = @nombre;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleOrDefaultAsync<string?>(
            session.Command(sql, new { nombre }, cancellationToken));
    }

    public async Task<bool> ExistsAsync(
        string nombre,
        int? exceptId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(COUNT(*) AS BIT)
            FROM dbo.T_Parametros
            WHERE TenantId = @TenantId
              AND Nombre = @nombre
              AND (@exceptId IS NULL OR IdParametro <> @exceptId);
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { nombre, exceptId }, cancellationToken));
    }

    public async Task<int> CreateAsync(
        ParametroWriteRequest request,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_Parametros (TenantId, Nombre, Value)
            VALUES (@TenantId, @Nombre, @Value);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, request, cancellationToken));
    }

    public async Task<bool> UpdateAsync(
        int id,
        ParametroWriteRequest request,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Parametros
            SET Nombre = @Nombre, Value = @Value
            WHERE TenantId = @TenantId AND IdParametro = @id;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.ExecuteAsync(
            session.Command(sql, new { id, request.Nombre, request.Value }, cancellationToken)) == 1;
    }

    public async Task<bool> DeleteAsync(int id, CancellationToken cancellationToken)
    {
        const string sql = """
            DELETE FROM dbo.T_Parametros
            WHERE TenantId = @TenantId AND IdParametro = @id;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.ExecuteAsync(
            session.Command(sql, new { id }, cancellationToken)) == 1;
    }
}
