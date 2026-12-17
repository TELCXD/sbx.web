using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Configuration;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Configuration;

public sealed class PaymentMethodConfigRepository(IDbSession session) : IPaymentMethodConfigRepository
{
    public async Task<IReadOnlyList<PaymentMethodSettingItem>> ListAsync(
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                mp.IdMetodoPago,
                mp.Codigo AS Code,
                mp.Nombre AS Name,
                CAST(ISNULL(mp.PermiteVuelto, 0) AS BIT) AS AllowsChange,
                CAST(ISNULL(mp.RequiereReferencia, 0) AS BIT) AS RequiresReference,
                CAST(ISNULL(config.Activo, 1) AS BIT) AS Active
            FROM dbo.T_MetodoPago mp
            LEFT JOIN dbo.T_MetodoPagoConfig config
                ON config.TenantId = @TenantId
               AND config.IdMetodoPago = mp.IdMetodoPago
            WHERE ISNULL(mp.Activo, 1) = 1
            ORDER BY mp.IdMetodoPago;
            """;

        await session.OpenAsync(cancellationToken);
        var items = await session.Connection.QueryAsync<PaymentMethodSettingItem>(
            session.Command(sql, null, cancellationToken));
        return items.ToList();
    }

    public async Task<bool> SetActiveAsync(
        int idMetodoPago,
        bool active,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            IF EXISTS (
                SELECT 1
                FROM dbo.T_MetodoPagoConfig
                WHERE TenantId = @TenantId
                  AND IdMetodoPago = @idMetodoPago
            )
            BEGIN
                UPDATE dbo.T_MetodoPagoConfig
                SET Activo = @active,
                    UpdateDate = @now,
                    IdUserAction = @idUserAction
                WHERE TenantId = @TenantId
                  AND IdMetodoPago = @idMetodoPago;
                SELECT 1;
            END
            ELSE
            BEGIN
                INSERT INTO dbo.T_MetodoPagoConfig
                    (TenantId, IdMetodoPago, Activo, UpdateDate, IdUserAction)
                VALUES
                    (@TenantId, @idMetodoPago, @active, @now, @idUserAction);
                SELECT 1;
            END;
            """;

        await session.OpenAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { idMetodoPago, active, now, idUserAction }, cancellationToken)) == 1;
    }
}
