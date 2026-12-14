using Dapper;
using Microsoft.Data.SqlClient;
using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Domain.Configuration;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Configuration;

public sealed class RangoNumeracionRepository(IDbSession session) : IRangoNumeracionRepository
{
    public async Task<IReadOnlyList<RangoNumeracion>> ListAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                Id_RangoNumeracion AS Id,
                TenantId,
                IdTienda,
                Id_TipoDocumentoRangoNumeracion AS IdTipoDocumento,
                ISNULL(Prefijo, N'') AS Prefijo,
                ISNULL(NumeroDesde, 0) AS NumeroDesde,
                ISNULL(NumeroHasta, 0) AS NumeroHasta,
                ISNULL(Consecutivo, 0) AS Consecutivo,
                ISNULL(NumeroResolucion, N'') AS NumeroResolucion,
                ISNULL(ClaveTecnica, N'') AS ClaveTecnica,
                FechaExpedicion,
                FechaVencimiento,
                ISNULL(Vencido, 0) AS Vencido,
                ISNULL(Active, 0) AS Active,
                ISNULL(EnUso, 0) AS EnUso,
                ISNULL(DocElectronico, 0) AS DocElectronico
            FROM dbo.T_RangoNumeracion
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
            ORDER BY Id_TipoDocumentoRangoNumeracion, Prefijo, Id_RangoNumeracion;
            """;

        await session.OpenAsync(cancellationToken);
        var items = await session.Connection.QueryAsync<RangoNumeracion>(
            session.Command(sql, new { idTienda = session.IdTienda ?? 0 }, cancellationToken));
        return items.ToList();
    }

    public async Task<int> CreateAsync(
        RangoNumeracionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_RangoNumeracion
                (TenantId, IdTienda, Id_TipoDocumentoRangoNumeracion, Prefijo,
                 NumeroDesde, NumeroHasta, Consecutivo, NumeroResolucion, ClaveTecnica,
                 FechaExpedicion, FechaVencimiento, Vencido, Active, EnUso, DocElectronico,
                 CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, @IdTipoDocumento, @Prefijo,
                 @NumeroDesde, @NumeroHasta, @NumeroDesde - 1, @NumeroResolucion, @ClaveTecnica,
                 @FechaExpedicion, @FechaVencimiento, @Vencido, @Active, @EnUso, @DocElectronico,
                 @Now, @IdUserAction);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var parameters = new
        {
            IdTienda = request.IdTienda,
            IdTipoDocumento = request.IdTipoDocumento,
            request.Prefijo,
            request.NumeroDesde,
            request.NumeroHasta,
            request.NumeroResolucion,
            request.ClaveTecnica,
            request.FechaExpedicion,
            request.FechaVencimiento,
            request.Vencido,
            request.Active,
            request.EnUso,
            request.DocElectronico,
            Now = now,
            IdUserAction = idUserAction
        };

        await session.OpenAsync(cancellationToken);
        try
        {
            return await session.Connection.QuerySingleAsync<int>(
                session.Command(sql, parameters, cancellationToken));
        }
        catch (SqlException exception) when (IsDuplicateKey(exception))
        {
            throw new InvalidOperationException(
                "Ya existe un rango con ese prefijo para la tienda y el tipo de documento.",
                exception);
        }
    }

    public async Task<bool> UpdateAsync(
        int id,
        RangoNumeracionWriteRequest request,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_RangoNumeracion
            SET Id_TipoDocumentoRangoNumeracion = @IdTipoDocumento,
                Prefijo = @Prefijo,
                NumeroDesde = @NumeroDesde,
                NumeroHasta = @NumeroHasta,
                Consecutivo = CASE
                    WHEN Consecutivo < @NumeroDesde THEN @NumeroDesde - 1
                    ELSE Consecutivo
                END,
                NumeroResolucion = @NumeroResolucion,
                ClaveTecnica = @ClaveTecnica,
                FechaExpedicion = @FechaExpedicion,
                FechaVencimiento = @FechaVencimiento,
                Vencido = @Vencido,
                Active = @Active,
                EnUso = @EnUso,
                DocElectronico = @DocElectronico,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND Id_RangoNumeracion = @id
              AND IdTienda = @IdTienda;
            """;

        var parameters = new
        {
            id,
            IdTienda = request.IdTienda,
            IdTipoDocumento = request.IdTipoDocumento,
            request.Prefijo,
            request.NumeroDesde,
            request.NumeroHasta,
            request.NumeroResolucion,
            request.ClaveTecnica,
            request.FechaExpedicion,
            request.FechaVencimiento,
            request.Vencido,
            request.Active,
            request.EnUso,
            request.DocElectronico,
            Now = now,
            IdUserAction = idUserAction
        };

        await session.OpenAsync(cancellationToken);
        try
        {
            return await session.Connection.ExecuteAsync(
                session.Command(sql, parameters, cancellationToken)) == 1;
        }
        catch (SqlException exception) when (IsDuplicateKey(exception))
        {
            throw new InvalidOperationException(
                "Ya existe un rango con ese prefijo para la tienda y el tipo de documento.",
                exception);
        }
    }

    public async Task<bool> SoftDeleteAsync(
        int id,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_RangoNumeracion
            SET Active = 0,
                EnUso = 0,
                UpdateDate = @Now,
                IdUserAction = @IdUserAction
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND Id_RangoNumeracion = @id
              AND Active = 1;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.ExecuteAsync(session.Command(
            sql,
            new { id, idTienda = session.IdTienda ?? 0, Now = now, IdUserAction = idUserAction },
            cancellationToken)) == 1;
    }

    private static bool IsDuplicateKey(SqlException exception)
        => exception.Number is 2601 or 2627;
}
