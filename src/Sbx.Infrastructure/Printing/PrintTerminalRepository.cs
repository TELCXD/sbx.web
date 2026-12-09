using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Printing;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Printing;

public sealed class PrintTerminalRepository(IDbSession session) : IPrintTerminalRepository
{
    public async Task<IReadOnlyList<PrintTerminalInfo>> ListAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT t.IdTerminal AS Id,
                   t.Codigo AS Code,
                   t.Nombre AS Name,
                   t.IdTienda AS IdTienda,
                   t.Activo AS Active,
                   t.LastSeenAt,
                   (SELECT COUNT(*)
                    FROM dbo.T_PrintJob j
                    WHERE j.TenantId = t.TenantId
                      AND j.IdTerminal = t.IdTerminal
                      AND j.Estado IN (N'Pending', N'Taken')) AS PendingJobs
            FROM dbo.T_PrintTerminal t
            WHERE t.TenantId = @TenantId
            ORDER BY t.Codigo;
            """;

        await session.OpenAsync(cancellationToken);
        var items = await session.Connection.QueryAsync<PrintTerminalInfo>(
            session.Command(sql, new { TenantId = tenantId }, cancellationToken));
        return items.ToList();
    }

    public async Task<PrintTerminalInfo?> GetAsync(
        int tenantId,
        int id,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT t.IdTerminal AS Id,
                   t.Codigo AS Code,
                   t.Nombre AS Name,
                   t.IdTienda AS IdTienda,
                   t.Activo AS Active,
                   t.LastSeenAt,
                   (SELECT COUNT(*)
                    FROM dbo.T_PrintJob j
                    WHERE j.TenantId = t.TenantId
                      AND j.IdTerminal = t.IdTerminal
                      AND j.Estado IN (N'Pending', N'Taken')) AS PendingJobs
            FROM dbo.T_PrintTerminal t
            WHERE t.TenantId = @TenantId
              AND t.IdTerminal = @id;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleOrDefaultAsync<PrintTerminalInfo>(
            session.Command(sql, new { TenantId = tenantId, id }, cancellationToken));
    }

    public async Task<int> CreateAsync(
        int tenantId,
        string code,
        string name,
        int? idTienda,
        string apiKeyHash,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_PrintTerminal
                (TenantId, IdTienda, Codigo, Nombre, ApiKeyHash, Activo, CreationDate)
            VALUES
                (@TenantId, @idTienda, @code, @name, @apiKeyHash, 1, SYSUTCDATETIME());
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<int>(
            session.Command(
                sql,
                new { TenantId = tenantId, idTienda, code, name, apiKeyHash },
                cancellationToken));
    }

    public async Task<bool> UpdateAsync(
        int tenantId,
        int id,
        PrintTerminalUpdate update,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_PrintTerminal
            SET Nombre = @name,
                IdTienda = @idTienda,
                Activo = @active
            WHERE TenantId = @TenantId
              AND IdTerminal = @id;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.ExecuteAsync(
            session.Command(
                sql,
                new { TenantId = tenantId, id, name = update.Name, idTienda = update.IdTienda, active = update.Active },
                cancellationToken)) == 1;
    }

    public async Task<bool> UpdateKeyAsync(
        int tenantId,
        int id,
        string apiKeyHash,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_PrintTerminal
            SET ApiKeyHash = @apiKeyHash
            WHERE TenantId = @TenantId
              AND IdTerminal = @id;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.ExecuteAsync(
            session.Command(sql, new { TenantId = tenantId, id, apiKeyHash }, cancellationToken)) == 1;
    }

    public async Task<bool> DeleteAsync(
        int tenantId,
        int id,
        CancellationToken cancellationToken)
    {
        const string sql = """
            DELETE FROM dbo.T_PrintTerminal
            WHERE TenantId = @TenantId
              AND IdTerminal = @id;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.ExecuteAsync(
            session.Command(sql, new { TenantId = tenantId, id }, cancellationToken)) == 1;
    }

    public async Task<PrintTerminalIdentity?> FindByCodeAsync(
        int tenantId,
        string code,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdTerminal AS Id, TenantId, IdTienda, Codigo AS Code
            FROM dbo.T_PrintTerminal
            WHERE TenantId = @TenantId
              AND Codigo = @code
              AND Activo = 1;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleOrDefaultAsync<PrintTerminalIdentity>(
            session.Command(sql, new { TenantId = tenantId, code }, cancellationToken));
    }

    public async Task<PrintTerminalAccount?> FindByKeyHashAsync(
        string apiKeyHash,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdTerminal AS Id, TenantId, IdTienda, Codigo AS Code, Activo AS Active
            FROM dbo.T_PrintTerminal
            WHERE ApiKeyHash = @apiKeyHash;
            """;

        await session.OpenAsync(cancellationToken);
        var row = await session.Connection.QuerySingleOrDefaultAsync<AccountRow>(
            session.Command(sql, new { apiKeyHash }, cancellationToken));

        return row is null
            ? null
            : new PrintTerminalAccount(
                new PrintTerminalIdentity(row.Id, row.TenantId, row.IdTienda, row.Code),
                row.Active);
    }

    public async Task TouchAsync(int terminalId, CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_PrintTerminal
            SET LastSeenAt = SYSUTCDATETIME()
            WHERE IdTerminal = @terminalId;
            """;

        await session.OpenAsync(cancellationToken);
        await session.Connection.ExecuteAsync(
            session.Command(sql, new { terminalId }, cancellationToken));
    }

    private sealed class AccountRow
    {
        public int Id { get; init; }
        public int TenantId { get; init; }
        public int? IdTienda { get; init; }
        public string Code { get; init; } = string.Empty;
        public bool Active { get; init; }
    }
}
