using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Printing;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Printing;

public sealed class PrintQueueRepository(IDbSession session) : IPrintQueueRepository
{
    public async Task<long> EnqueueAsync(
        int tenantId,
        int? idTienda,
        int? idTerminal,
        string documentType,
        int? referenceId,
        string? title,
        string payload,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_PrintJob
                (TenantId, IdTienda, IdTerminal, Tipo, RefId, Titulo, Payload, Estado, Intentos, CreadoEn)
            VALUES
                (@TenantId, @idTienda, @idTerminal, @documentType, @referenceId, @title, @payload,
                 N'Pending', 0, SYSUTCDATETIME());
            SELECT CAST(SCOPE_IDENTITY() AS BIGINT);
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<long>(
            session.Command(
                sql,
                new
                {
                    TenantId = tenantId,
                    idTienda,
                    idTerminal,
                    documentType,
                    referenceId,
                    title,
                    payload
                },
                cancellationToken));
    }

    public async Task<IReadOnlyList<PrintJobLease>> ClaimAsync(
        int tenantId,
        int? idTienda,
        int terminalId,
        int max,
        int expirationMinutes,
        int maxAttempts,
        CancellationToken cancellationToken)
    {
        const string expireSql = """
            UPDATE dbo.T_PrintJob
            SET Estado = N'Expired', CompletadoEn = SYSUTCDATETIME()
            WHERE TenantId = @TenantId
              AND Estado = N'Pending'
              AND CreadoEn < DATEADD(MINUTE, -@expirationMinutes, SYSUTCDATETIME());
            """;

        const string recoverFailedSql = """
            UPDATE dbo.T_PrintJob
            SET Estado = N'Failed',
                CompletadoEn = SYSUTCDATETIME(),
                Error = COALESCE(Error, N'El agente no confirmó la impresión.')
            WHERE TenantId = @TenantId
              AND Estado = N'Taken'
              AND TomadoEn < DATEADD(MINUTE, -5, SYSUTCDATETIME())
              AND Intentos >= @maxAttempts;
            """;

        const string recoverPendingSql = """
            UPDATE dbo.T_PrintJob
            SET Estado = N'Pending', NextAttemptAt = SYSUTCDATETIME()
            WHERE TenantId = @TenantId
              AND Estado = N'Taken'
              AND TomadoEn < DATEADD(MINUTE, -5, SYSUTCDATETIME())
              AND Intentos < @maxAttempts;
            """;

        const string claimSql = """
            UPDATE TOP (@max) dbo.T_PrintJob
            SET Estado = N'Taken',
                IdTerminal = @terminalId,
                TomadoEn = SYSUTCDATETIME(),
                Intentos = Intentos + 1
            OUTPUT inserted.Id,
                   inserted.Tipo AS DocumentType,
                   inserted.Titulo AS Title,
                   inserted.Payload
            WHERE TenantId = @TenantId
              AND Estado = N'Pending'
              AND (NextAttemptAt IS NULL OR NextAttemptAt <= SYSUTCDATETIME())
              AND (IdTerminal = @terminalId
                   OR (IdTerminal IS NULL
                       AND (@idTienda IS NULL OR IdTienda IS NULL OR IdTienda = @idTienda)));
            """;

        await session.OpenAsync(cancellationToken);

        var parameters = new
        {
            TenantId = tenantId,
            idTienda,
            terminalId,
            max,
            expirationMinutes,
            maxAttempts
        };

        await session.Connection.ExecuteAsync(
            session.Command(expireSql, parameters, cancellationToken));
        await session.Connection.ExecuteAsync(
            session.Command(recoverFailedSql, parameters, cancellationToken));
        await session.Connection.ExecuteAsync(
            session.Command(recoverPendingSql, parameters, cancellationToken));

        var jobs = await session.Connection.QueryAsync<PrintJobLease>(
            session.Command(claimSql, parameters, cancellationToken));
        return jobs.ToList();
    }

    public async Task CompleteAsync(
        int tenantId,
        int terminalId,
        long jobId,
        bool ok,
        string? error,
        int maxAttempts,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_PrintJob
            SET Estado = CASE
                    WHEN @ok = 1 THEN N'Done'
                    WHEN Intentos >= @maxAttempts THEN N'Failed'
                    ELSE N'Pending'
                END,
                CompletadoEn = CASE
                    WHEN @ok = 1 OR Intentos >= @maxAttempts THEN SYSUTCDATETIME()
                    ELSE NULL
                END,
                NextAttemptAt = CASE
                    WHEN @ok = 0 AND Intentos < @maxAttempts
                        THEN DATEADD(SECOND, 30, SYSUTCDATETIME())
                    ELSE NULL
                END,
                Error = CASE WHEN @ok = 1 THEN NULL ELSE @error END
            WHERE TenantId = @TenantId
              AND Id = @jobId
              AND IdTerminal = @terminalId
              AND Estado = N'Taken';
            """;

        await session.OpenAsync(cancellationToken);
        await session.Connection.ExecuteAsync(
            session.Command(
                sql,
                new
                {
                    TenantId = tenantId,
                    terminalId,
                    jobId,
                    ok,
                    error = Truncate(error, 500),
                    maxAttempts
                },
                cancellationToken));
    }

    public async Task<PrintJobStatus?> GetStatusAsync(
        int tenantId,
        long jobId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT Id, Estado AS State, Intentos AS Attempts, Error
            FROM dbo.T_PrintJob
            WHERE TenantId = @TenantId
              AND Id = @jobId;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleOrDefaultAsync<PrintJobStatus>(
            session.Command(sql, new { TenantId = tenantId, jobId }, cancellationToken));
    }

    public async Task<int> CountPendingAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM dbo.T_PrintJob
            WHERE TenantId = @TenantId
              AND Estado IN (N'Pending', N'Taken');
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { TenantId = tenantId }, cancellationToken));
    }

    private static string? Truncate(string? value, int max)
        => value is null || value.Length <= max ? value : value[..max];
}
