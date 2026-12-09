using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Integrations;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Integrations;

public sealed class NumberingRepository(IDbSession session) : INumberingRepository
{
    public async Task<DocumentNumber> ReserveAsync(
        int idTienda,
        int idTipoDocumento,
        string prefijo,
        CancellationToken cancellationToken)
    {
        const string sql = """
            DECLARE @Updated TABLE
            (
                Prefijo NVARCHAR(10),
                Consecutivo BIGINT
            );

            UPDATE TOP (1) dbo.T_RangoNumeracion WITH (UPDLOCK, ROWLOCK)
            SET Consecutivo = Consecutivo + 1
            OUTPUT inserted.Prefijo, inserted.Consecutivo INTO @Updated
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND Id_TipoDocumentoRangoNumeracion = @idTipoDocumento
              AND Prefijo = @prefijo
              AND Active = 1
              AND EnUso = 1
              AND Vencido = 0
              AND Consecutivo < NumeroHasta;

            SELECT Prefijo, Consecutivo FROM @Updated;
            """;

        var number = await session.Connection.QuerySingleOrDefaultAsync<DocumentNumber>(
            session.Command(sql, new { idTienda, idTipoDocumento, prefijo }, cancellationToken));

        return number ?? throw new InvalidOperationException(
            "No hay un rango de numeración activo disponible para el documento.");
    }

    public async Task<DocumentNumber> ReserveAsync(
        int idTienda,
        int idTipoDocumento,
        CancellationToken cancellationToken)
    {
        const string sql = """
            DECLARE @Updated TABLE
            (
                Prefijo NVARCHAR(10),
                Consecutivo BIGINT
            );

            UPDATE dbo.T_RangoNumeracion WITH (UPDLOCK, ROWLOCK)
            SET Consecutivo = Consecutivo + 1
            OUTPUT inserted.Prefijo, inserted.Consecutivo INTO @Updated
            WHERE Id_RangoNumeracion =
            (
                SELECT TOP (1) Id_RangoNumeracion
                FROM dbo.T_RangoNumeracion WITH (UPDLOCK, ROWLOCK)
                WHERE TenantId = @TenantId
                  AND IdTienda = @idTienda
                  AND Id_TipoDocumentoRangoNumeracion = @idTipoDocumento
                  AND Active = 1
                  AND EnUso = 1
                  AND Vencido = 0
                  AND Consecutivo < NumeroHasta
                ORDER BY Id_RangoNumeracion
            );

            SELECT Prefijo, Consecutivo FROM @Updated;
            """;

        var number = await session.Connection.QuerySingleOrDefaultAsync<DocumentNumber>(
            session.Command(sql, new { idTienda, idTipoDocumento }, cancellationToken));

        return number ?? throw new InvalidOperationException(
            "No hay un rango de numeración activo disponible para el documento.");
    }
}

public sealed class InvoiceOutboxRepository(IDbSession session) : IInvoiceOutboxRepository
{
    public async Task EnqueueAsync(
        InvoiceOutboxMessage message,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_InvoiceOutbox
                (TenantId, IdTienda, DocumentType, EntityId, RequestId, Payload, State, Attempts, CreationDate)
            VALUES
                (@TenantId, @IdTienda, @DocumentType, @EntityId, @RequestId, @Payload, N'PENDIENTE', 0, @CreationDate);
            """;

        await session.Connection.ExecuteAsync(session.Command(sql, message, cancellationToken));
    }
}
