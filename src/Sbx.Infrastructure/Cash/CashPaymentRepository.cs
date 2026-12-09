using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Cash;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Cash;

public sealed class CashPaymentRepository(IDbSession session) : ICashPaymentRepository
{
    private const string SelectSql = """
        SELECT
            p.IdPago AS Id,
            p.IdTienda,
            p.IdProveedor,
            pr.NombreRazonSocial AS SupplierName,
            ISNULL(p.IdAperturaCierreCaja, 0) AS SessionId,
            ISNULL(p.ValorPago, 0) AS Amount,
            ISNULL(p.Descripcion, N'') AS Description,
            ISNULL(p.Categoria, N'OTRO') AS Category,
            p.Referencia AS Reference,
            ISNULL(p.Estado, N'REGISTRADO') AS State,
            ISNULL(p.CreationDate, SYSUTCDATETIME()) AS CreatedAt,
            ISNULL(p.IdUserAction, 0) AS IdUser,
            COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(ISNULL(u.Name, N''), N' ', ISNULL(u.LastName, N'')))), N''), u.UserName, N'') AS UserName,
            p.AnuladoAt AS VoidedAt,
            p.AnuladoBy AS VoidedBy,
            COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(ISNULL(vu.Name, N''), N' ', ISNULL(vu.LastName, N'')))), N''), vu.UserName, N'') AS VoidedByName,
            p.AnulacionMotivo AS VoidReason,
            c.Estado AS SessionState,
            c.FechaHoraApertura AS SessionOpenedAt
        FROM dbo.T_Pagos p
        LEFT JOIN dbo.T_Proveedores pr
          ON pr.IdProveedor = p.IdProveedor
         AND pr.TenantId = p.TenantId
        LEFT JOIN dbo.T_User u
          ON u.IdUser = p.IdUserAction
         AND u.TenantId = p.TenantId
        LEFT JOIN dbo.T_User vu
          ON vu.IdUser = p.AnuladoBy
         AND vu.TenantId = p.TenantId
        LEFT JOIN dbo.T_AperturaCierreCaja c
          ON c.IdApertura_Cierre_caja = p.IdAperturaCierreCaja
         AND c.TenantId = p.TenantId
        """;

    public async Task<IReadOnlyList<CashPaymentDto>> ListBySessionAsync(
        int idTienda,
        int? idUser,
        int sessionId,
        CancellationToken cancellationToken)
    {
        var sql = SelectSql + """

            WHERE p.TenantId = @TenantId
              AND p.IdTienda = @idTienda
              AND (@idUser IS NULL OR p.IdUserAction = @idUser)
              AND p.IdAperturaCierreCaja = @sessionId
            ORDER BY p.CreationDate DESC, p.IdPago DESC;
            """;

        var rows = await session.Connection.QueryAsync<CashPaymentDto>(
            session.Command(sql, new { idTienda, idUser, sessionId }, cancellationToken));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<CashPaymentDto>> ListAsync(
        int idTienda,
        int? idUser,
        CashPaymentFilter filter,
        CancellationToken cancellationToken)
    {
        var sql = SelectSql + """

            WHERE p.TenantId = @TenantId
              AND p.IdTienda = @idTienda
              AND (@idUser IS NULL OR p.IdUserAction = @idUser)
              AND (@from IS NULL OR p.CreationDate >= @from)
              AND (@to IS NULL OR p.CreationDate < DATEADD(day, 1, @to))
              AND (@sessionId IS NULL OR p.IdAperturaCierreCaja = @sessionId)
              AND (@idProveedor IS NULL OR p.IdProveedor = @idProveedor)
              AND (@category IS NULL OR p.Categoria = @category)
              AND (@state IS NULL OR p.Estado = @state)
              AND (
                    @term IS NULL
                    OR ISNULL(p.Descripcion, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(p.Referencia, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(pr.NombreRazonSocial, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(pr.NumeroDocumento, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(u.UserName, N'') LIKE N'%' + @term + N'%'
              )
            ORDER BY p.CreationDate DESC, p.IdPago DESC;
            """;

        var rows = await session.Connection.QueryAsync<CashPaymentDto>(
            session.Command(sql, new
            {
                idTienda,
                idUser,
                from = filter.From,
                to = filter.To,
                sessionId = filter.SessionId,
                idProveedor = filter.IdProveedor,
                category = filter.Category,
                state = filter.State,
                term = filter.Term
            }, cancellationToken));
        return rows.Take(filter.Take).ToList();
    }

    public async Task<CashPaymentDto?> GetByIdAsync(
        int idTienda,
        int paymentId,
        CancellationToken cancellationToken)
    {
        var sql = SelectSql + """

            WHERE p.TenantId = @TenantId
              AND p.IdTienda = @idTienda
              AND p.IdPago = @paymentId;
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<CashPaymentDto>(
            session.Command(sql, new { idTienda, paymentId }, cancellationToken));
    }

    public async Task<int> CreateAsync(
        int idTienda,
        int sessionId,
        int idUser,
        CreateCashPaymentCommand command,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_Pagos
                (TenantId, IdTienda, IdAperturaCierreCaja, IdProveedor, ValorPago,
                 Descripcion, Categoria, Referencia, Estado, CreationDate, IdUserAction)
            SELECT
                @TenantId, @idTienda, @sessionId, @IdProveedor, @Amount,
                @Description, @Category, @Reference, N'REGISTRADO', @Now, @idUser
            WHERE EXISTS (
                SELECT 1
                FROM dbo.T_AperturaCierreCaja c
                WHERE c.TenantId = @TenantId
                  AND c.IdTienda = @idTienda
                  AND c.IdApertura_Cierre_caja = @sessionId
                  AND c.IdUserAction = @idUser
                  AND c.Estado = N'ABIERTA'
            )
              AND (
                    @IdProveedor IS NULL
                    OR EXISTS (
                        SELECT 1
                        FROM dbo.T_Proveedores pr
                        WHERE pr.TenantId = @TenantId
                          AND pr.IdProveedor = @IdProveedor
                          AND ISNULL(pr.Estado, 0) = 1
                    )
              );

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<int?>(
            session.Command(sql, new
            {
                idTienda,
                sessionId,
                idUser,
                command.IdProveedor,
                command.Amount,
                command.Description,
                command.Category,
                command.Reference,
                Now = now
            }, cancellationToken)) ?? 0;
    }

    public async Task<bool> VoidAsync(
        int idTienda,
        int paymentId,
        int idUser,
        string? reason,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE p
            SET Estado = N'ANULADO',
                AnuladoAt = @Now,
                AnuladoBy = @idUser,
                AnulacionMotivo = @reason,
                UpdateDate = @Now
            FROM dbo.T_Pagos p
            INNER JOIN dbo.T_AperturaCierreCaja c
              ON c.IdApertura_Cierre_caja = p.IdAperturaCierreCaja
             AND c.TenantId = p.TenantId
            WHERE p.TenantId = @TenantId
              AND p.IdTienda = @idTienda
              AND p.IdPago = @paymentId
              AND p.Estado = N'REGISTRADO'
              AND c.Estado = N'ABIERTA'
              AND c.IdUserAction = @idUser;
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new { idTienda, paymentId, idUser, reason, Now = now }, cancellationToken));
        return affected == 1;
    }

    public async Task<IReadOnlyList<SupplierLookupItem>> SearchSuppliersAsync(
        string? term,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                p.IdProveedor AS Id,
                ISNULL(p.NumeroDocumento, N'') AS Document,
                ISNULL(p.NombreRazonSocial, N'') AS Name
            FROM dbo.T_Proveedores p
            WHERE p.TenantId = @TenantId
              AND ISNULL(p.Estado, 0) = 1
              AND (
                    @term IS NULL
                    OR @term = N''
                    OR ISNULL(p.NumeroDocumento, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(p.NombreRazonSocial, N'') LIKE N'%' + @term + N'%'
              )
            ORDER BY ISNULL(p.NombreRazonSocial, N''), p.IdProveedor;
            """;

        var rows = await session.Connection.QueryAsync<SupplierLookupItem>(
            session.Command(sql, new { term, take }, cancellationToken));
        return rows.ToList();
    }
}
