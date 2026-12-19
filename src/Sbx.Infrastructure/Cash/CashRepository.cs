using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Cash;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Cash;

public sealed class CashRepository(IDbSession session, IClock clock) : ICashRepository
{
    public async Task<CashSessionDto?> GetOpenAsync(
        int idTienda,
        int idUser,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (1)
                IdApertura_Cierre_caja AS Id,
                IdTienda,
                IdUserAction AS IdUser,
                FechaHoraApertura AS OpenedAt,
                MontoInicialDeclarado AS DeclaredOpeningAmount,
                FechaHoraCierre AS ClosedAt,
                MontoFinalDeclarado AS DeclaredClosingAmount,
                Estado AS State
            FROM dbo.T_AperturaCierreCaja
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdUserAction = @idUser
              AND Estado = N'ABIERTA'
            ORDER BY FechaHoraApertura DESC
            """;

        return await session.Connection.QuerySingleOrDefaultAsync<CashSessionDto>(
            session.Command(sql, new { idTienda, idUser }, cancellationToken));
    }

    public async Task<int> OpenAsync(OpenCashCommand command, CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_AperturaCierreCaja
                (TenantId, IdTienda, IdUserAction, FechaHoraApertura, MontoInicialDeclarado, Estado)
            VALUES
                (@TenantId, @IdTienda, @IdUser, @Now, @InitialAmount, N'ABIERTA');
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var now = await clock.NowAsync(cancellationToken);
        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new
            {
                command.IdTienda,
                IdUser = command.IdUser,
                command.InitialAmount,
                Now = now
            }, cancellationToken));
    }

    public async Task<CashTotals> GetTotalsAsync(
        int idTienda,
        int sessionId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            ;WITH CreditNotes AS
            (
                SELECT
                    nc.IdMetodoPago,
                    SUM(d.PrecioUnitario * d.Cantidad - ISNULL(d.Descuento, 0) + ISNULL(d.Impuesto, 0)) AS Total
                FROM dbo.T_NotaCredito nc
                INNER JOIN dbo.T_NotaCreditoDetalle d
                    ON d.TenantId = nc.TenantId
                   AND d.IdNotaCredito = nc.IdNotaCredito
                INNER JOIN dbo.T_Ventas nv
                    ON nv.IdVenta = nc.IdVenta
                   AND nv.TenantId = nc.TenantId
                WHERE nc.TenantId = @TenantId
                  AND nc.IdTienda = @idTienda
                  AND nc.IdAperturaCierreCaja = @sessionId
                  AND ISNULL(nc.Estado, N'') <> N'ANULADA'
                  AND (ISNULL(nv.Estado, N'') <> N'ANULADA' OR ISNULL(nv.IdAperturaCierreCaja, -1) <> @sessionId)
                GROUP BY nc.IdMetodoPago
            ),
            Movements AS
            (
                SELECT mp.Codigo, pv.Monto
                FROM dbo.T_PagosVenta pv
                INNER JOIN dbo.T_MetodoPago mp ON mp.IdMetodoPago = pv.IdMetodoPago
                INNER JOIN dbo.T_Ventas v ON v.IdVenta = pv.IdVenta
                WHERE v.TenantId = @TenantId
                  AND v.IdTienda = @idTienda
                  AND v.IdAperturaCierreCaja = @sessionId
                  AND v.Estado <> N'ANULADA'
                  AND pv.IdSeparadoAbono IS NULL
                UNION ALL
                SELECT mp.Codigo, -cn.Total
                FROM CreditNotes cn
                INNER JOIN dbo.T_MetodoPago mp ON mp.IdMetodoPago = cn.IdMetodoPago
                WHERE cn.IdMetodoPago IS NOT NULL
                UNION ALL
                SELECT mp.Codigo, sa.Monto
                FROM dbo.T_SeparadoAbonos sa
                INNER JOIN dbo.T_MetodoPago mp ON mp.IdMetodoPago = sa.IdMetodoPago
                WHERE sa.TenantId = @TenantId
                  AND sa.IdTienda = @idTienda
                  AND sa.IdAperturaCierreCaja = @sessionId
            )
            SELECT
                (SELECT ISNULL(SUM(dv.PrecioUnitario * dv.Cantidad - ISNULL(dv.Descuento, 0) + ISNULL(dv.Impuesto, 0)), 0)
                 FROM dbo.T_DetalleVenta dv
                 INNER JOIN dbo.T_Ventas v ON v.IdVenta = dv.IdVenta
                  WHERE v.TenantId = @TenantId
                    AND v.IdTienda = @idTienda
                    AND v.IdAperturaCierreCaja = @sessionId
                   AND v.Estado <> N'ANULADA')
                 - ISNULL((SELECT SUM(Total) FROM CreditNotes), 0) AS Sales,
                ISNULL((SELECT SUM(CASE WHEN Codigo = N'EF' THEN Monto ELSE 0 END) FROM Movements), 0) AS Cash,
                ISNULL((SELECT SUM(CASE WHEN Codigo = N'NQ' THEN Monto ELSE 0 END) FROM Movements), 0) AS Nequi,
                ISNULL((SELECT SUM(CASE WHEN Codigo = N'DV' THEN Monto ELSE 0 END) FROM Movements), 0) AS DaviPlata,
                ISNULL((SELECT SUM(CASE WHEN Codigo = N'BN' THEN Monto ELSE 0 END) FROM Movements), 0) AS BancolombiaQr,
                ISNULL((SELECT SUM(CASE WHEN Codigo = N'TR' THEN Monto ELSE 0 END) FROM Movements), 0) AS Transferencia,
                ISNULL((SELECT SUM(CASE WHEN Codigo = N'TC' THEN Monto ELSE 0 END) FROM Movements), 0) AS TarjetaCredito,
                ISNULL((SELECT SUM(CASE WHEN Codigo = N'TD' THEN Monto ELSE 0 END) FROM Movements), 0) AS TarjetaDebito,
                (SELECT ISNULL(SUM(CASE WHEN p.Estado = N'REGISTRADO' THEN p.ValorPago ELSE 0 END), 0)
                 FROM dbo.T_Pagos p
                  WHERE p.TenantId = @TenantId
                    AND p.IdTienda = @idTienda
                    AND p.IdAperturaCierreCaja = @sessionId) AS CashOut,
                ISNULL((SELECT SUM(CASE WHEN Codigo = N'SC' THEN Monto ELSE 0 END) FROM Movements), 0) AS Sistecredito;
            """;

        var totals = await session.Connection.QuerySingleAsync<CashTotals>(
            session.Command(sql, new { idTienda, sessionId }, cancellationToken));
        var breakdown = await GetMethodBreakdownsAsync(idTienda, sessionId, cancellationToken);
        return totals with { Breakdown = breakdown };
    }

    private async Task<IReadOnlyDictionary<string, CashMethodBreakdown>> GetMethodBreakdownsAsync(
        int idTienda,
        int sessionId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            ;WITH CreditNotes AS
            (
                SELECT
                    nc.IdMetodoPago,
                    SUM(d.PrecioUnitario * d.Cantidad - ISNULL(d.Descuento, 0) + ISNULL(d.Impuesto, 0)) AS Total
                FROM dbo.T_NotaCredito nc
                INNER JOIN dbo.T_NotaCreditoDetalle d
                    ON d.TenantId = nc.TenantId
                   AND d.IdNotaCredito = nc.IdNotaCredito
                INNER JOIN dbo.T_Ventas nv
                    ON nv.IdVenta = nc.IdVenta
                   AND nv.TenantId = nc.TenantId
                WHERE nc.TenantId = @TenantId
                  AND nc.IdTienda = @idTienda
                  AND nc.IdAperturaCierreCaja = @sessionId
                  AND ISNULL(nc.Estado, N'') <> N'ANULADA'
                  AND (ISNULL(nv.Estado, N'') <> N'ANULADA' OR ISNULL(nv.IdAperturaCierreCaja, -1) <> @sessionId)
                GROUP BY nc.IdMetodoPago
            ),
            Items AS
            (
                SELECT mp.Codigo, pv.Monto, CAST(0 AS BIT) AS IsSeparated, CAST(0 AS BIT) AS IsCreditNote
                FROM dbo.T_PagosVenta pv
                INNER JOIN dbo.T_MetodoPago mp ON mp.IdMetodoPago = pv.IdMetodoPago
                INNER JOIN dbo.T_Ventas v ON v.IdVenta = pv.IdVenta
                WHERE v.TenantId = @TenantId
                  AND v.IdTienda = @idTienda
                  AND v.IdAperturaCierreCaja = @sessionId
                  AND v.Estado <> N'ANULADA'
                  AND pv.IdSeparadoAbono IS NULL
                UNION ALL
                SELECT mp.Codigo, -cn.Total, CAST(0 AS BIT), CAST(1 AS BIT) AS IsCreditNote
                FROM CreditNotes cn
                INNER JOIN dbo.T_MetodoPago mp ON mp.IdMetodoPago = cn.IdMetodoPago
                WHERE cn.IdMetodoPago IS NOT NULL
                UNION ALL
                SELECT mp.Codigo, sa.Monto, CAST(1 AS BIT) AS IsSeparated, CAST(0 AS BIT) AS IsCreditNote
                FROM dbo.T_SeparadoAbonos sa
                INNER JOIN dbo.T_MetodoPago mp ON mp.IdMetodoPago = sa.IdMetodoPago
                WHERE sa.TenantId = @TenantId
                  AND sa.IdTienda = @idTienda
                  AND sa.IdAperturaCierreCaja = @sessionId
            )
            SELECT
                Codigo AS Code,
                ISNULL(SUM(CASE WHEN IsSeparated = 0 THEN Monto ELSE 0 END), 0) AS Sales,
                ISNULL(SUM(CASE WHEN IsSeparated = 1 THEN Monto ELSE 0 END), 0) AS Separated,
                ISNULL(SUM(CASE WHEN IsCreditNote = 1 THEN -Monto ELSE 0 END), 0) AS Credited
            FROM Items
            GROUP BY Codigo;
            """;
        var rows = await session.Connection.QueryAsync<MethodBreakdownRow>(
            session.Command(sql, new { idTienda, sessionId }, cancellationToken));
        return rows.ToDictionary(
            row => row.Code,
            row => new CashMethodBreakdown(row.Sales, row.Separated, row.Credited),
            StringComparer.OrdinalIgnoreCase);
    }

    private sealed class MethodBreakdownRow
    {
        public string Code { get; init; } = string.Empty;
        public decimal Sales { get; init; }
        public decimal Separated { get; init; }
        public decimal Credited { get; init; }
    }

    public async Task<IReadOnlyList<CashSessionListItem>> ListAsync(
        int idTienda,
        int? idUser,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                c.IdApertura_Cierre_caja AS Id,
                c.IdTienda,
                c.IdUserAction AS IdUser,
                COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(ISNULL(u.Name, N''), N' ', ISNULL(u.LastName, N'')))), N''), u.UserName, N'') AS UserName,
                c.FechaHoraApertura AS OpenedAt,
                c.FechaHoraCierre AS ClosedAt,
                c.MontoInicialDeclarado AS DeclaredOpeningAmount,
                c.MontoFinalDeclarado AS DeclaredClosingAmount,
                c.VentasTotales AS Sales,
                c.Diferencia AS Difference,
                COALESCE(
                    c.SalidasEfectivo,
                    (SELECT ISNULL(SUM(CASE WHEN p.Estado = N'REGISTRADO' THEN p.ValorPago ELSE 0 END), 0)
                     FROM dbo.T_Pagos p
                     WHERE p.TenantId = c.TenantId
                       AND p.IdTienda = c.IdTienda
                       AND p.IdAperturaCierreCaja = c.IdApertura_Cierre_caja)) AS CashOut,
                c.Estado AS State
            FROM dbo.T_AperturaCierreCaja c
            LEFT JOIN dbo.T_User u
              ON u.IdUser = c.IdUserAction
             AND u.TenantId = c.TenantId
            WHERE c.TenantId = @TenantId
              AND c.IdTienda = @idTienda
              AND (@idUser IS NULL OR c.IdUserAction = @idUser)
            ORDER BY c.FechaHoraApertura DESC
            """;

        var rows = await session.Connection.QueryAsync<CashSessionListItem>(
            session.Command(sql, new { idTienda, idUser, take }, cancellationToken));
        return rows.ToList();
    }

    public async Task<CashSessionDetailDto?> GetByIdAsync(
        int idTienda,
        int sessionId,
        int? idUser,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                c.IdApertura_Cierre_caja AS Id,
                c.IdTienda,
                c.IdUserAction AS IdUser,
                COALESCE(NULLIF(LTRIM(RTRIM(CONCAT(ISNULL(u.Name, N''), N' ', ISNULL(u.LastName, N'')))), N''), u.UserName, N'') AS UserName,
                c.FechaHoraApertura AS OpenedAt,
                c.FechaHoraCierre AS ClosedAt,
                c.MontoInicialDeclarado AS DeclaredOpeningAmount,
                c.MontoFinalDeclarado AS DeclaredClosingAmount,
                c.VentasTotales AS Sales,
                c.Diferencia AS Difference,
                c.Estado AS State,
                ISNULL(c.PagosEnEfectivo, 0) AS Cash,
                ISNULL(c.PagosEnNequi, 0) AS Nequi,
                ISNULL(c.PagosEnDaviPlata, 0) AS DaviPlata,
                ISNULL(c.PagosEnBancolombiaQR, 0) AS BancolombiaQr,
                ISNULL(c.PagosEnTransferencia, 0) AS Transferencia,
                ISNULL(c.PagosEnTarjetaCredito, 0) AS TarjetaCredito,
                ISNULL(c.PagosEnTarjetaDebito, 0) AS TarjetaDebito,
                ISNULL(c.SalidasEfectivo, 0) AS CashOut,
                ISNULL(c.PagosEnSistecredito, 0) AS Sistecredito
            FROM dbo.T_AperturaCierreCaja c
            LEFT JOIN dbo.T_User u
              ON u.IdUser = c.IdUserAction
             AND u.TenantId = c.TenantId
            WHERE c.TenantId = @TenantId
              AND c.IdTienda = @idTienda
              AND c.IdApertura_Cierre_caja = @sessionId
              AND (@idUser IS NULL OR c.IdUserAction = @idUser)
            """;

        var row = await session.Connection.QuerySingleOrDefaultAsync<CashSessionDetailRow>(
            session.Command(sql, new { idTienda, sessionId, idUser }, cancellationToken));
        if (row is null)
        {
            return null;
        }

        var totals = row.State == "ABIERTA"
            ? await GetTotalsAsync(idTienda, sessionId, cancellationToken)
            : new CashTotals(
                row.Sales ?? 0m,
                row.Cash,
                row.Nequi,
                row.DaviPlata,
                row.BancolombiaQr,
                row.Transferencia,
                row.TarjetaCredito,
                row.TarjetaDebito,
                row.CashOut,
                row.Sistecredito);

        if (row.State != "ABIERTA")
        {
            var breakdown = await GetMethodBreakdownsAsync(idTienda, sessionId, cancellationToken);
            totals = totals with { Breakdown = breakdown };
        }

        var sales = row.State == "ABIERTA" ? totals.Sales : row.Sales;
        var difference = row.State == "ABIERTA" && row.DeclaredClosingAmount.HasValue
            ? row.DeclaredClosingAmount.Value - (row.DeclaredOpeningAmount + totals.Cash - totals.CashOut)
            : row.Difference;

        return new CashSessionDetailDto(
            row.Id,
            row.IdTienda,
            row.IdUser,
            row.UserName,
            row.OpenedAt,
            row.ClosedAt,
            row.DeclaredOpeningAmount,
            row.DeclaredClosingAmount,
            sales,
            difference,
            row.State,
            totals);
    }

    private sealed record CashSessionDetailRow(
        int Id,
        int IdTienda,
        int IdUser,
        string UserName,
        DateTime OpenedAt,
        DateTime? ClosedAt,
        decimal DeclaredOpeningAmount,
        decimal? DeclaredClosingAmount,
        decimal? Sales,
        decimal? Difference,
        string State,
        decimal Cash,
        decimal Nequi,
        decimal DaviPlata,
        decimal BancolombiaQr,
        decimal Transferencia,
        decimal TarjetaCredito,
        decimal TarjetaDebito,
        decimal CashOut,
        decimal Sistecredito);

    public async Task CloseAsync(
        CloseCashCommand command,
        int sessionId,
        CashTotals totals,
        decimal difference,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_AperturaCierreCaja
            SET FechaHoraCierre = @Now,
                MontoFinalDeclarado = @FinalAmount,
                VentasTotales = @Sales,
                PagosEnEfectivo = @Cash,
                Diferencia = @Difference,
                Estado = N'CERRADA',
                PagosEnNequi = @Nequi,
                PagosEnDaviPlata = @DaviPlata,
                PagosEnBancolombiaQR = @BancolombiaQr,
                PagosEnTransferencia = @Transferencia,
                PagosEnTarjetaCredito = @TarjetaCredito,
                PagosEnTarjetaDebito = @TarjetaDebito,
                SalidasEfectivo = @CashOut,
                PagosEnSistecredito = @Sistecredito
            WHERE TenantId = @TenantId
              AND IdApertura_Cierre_caja = @sessionId
              AND IdTienda = @IdTienda
              AND Estado = N'ABIERTA';
            """;

        var now = await clock.NowAsync(cancellationToken);
        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                Now = now,
                command.FinalAmount,
                difference,
                totals.Sales,
                totals.Cash,
                totals.Nequi,
                totals.DaviPlata,
                totals.BancolombiaQr,
                totals.Transferencia,
                totals.TarjetaCredito,
                totals.TarjetaDebito,
                totals.CashOut,
                totals.Sistecredito,
                sessionId,
                command.IdTienda
            }, cancellationToken));

        if (affected != 1)
        {
            throw new InvalidOperationException("No se pudo cerrar la sesión de caja.");
        }
    }
}
