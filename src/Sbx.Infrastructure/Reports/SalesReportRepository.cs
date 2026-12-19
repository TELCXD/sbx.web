using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Reports;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Reports;

public sealed class SalesReportRepository(IDbSession session) : ISalesReportRepository
{
    private const string FilteredSalesCte = """
        ;WITH FilteredSales AS
        (
            SELECT
                v.IdVenta,
                v.CreationDate,
                v.IdVendedor,
                v.IdUserAction,
                v.IdCliente,
                v.IdMetodoPago,
                v.Estado
            FROM dbo.T_Ventas v
            WHERE v.TenantId = @TenantId
              AND v.IdTienda = @IdTienda
              AND (@IdUser IS NULL OR v.IdUserAction = @IdUser)
              AND v.CreationDate >= @From
              AND v.CreationDate < DATEADD(day, 1, @To)
              AND (@IdVendedor IS NULL OR v.IdVendedor = @IdVendedor)
              AND (@IdCliente IS NULL OR v.IdCliente = @IdCliente)
              AND (@IdMetodoPago IS NULL OR v.IdMetodoPago = @IdMetodoPago)
              AND (@Estado IS NULL OR v.Estado = @Estado)
              AND (@IdProducto IS NULL OR EXISTS
              (
                  SELECT 1
                  FROM dbo.T_DetalleVenta df
                  WHERE df.TenantId = v.TenantId
                    AND df.IdVenta = v.IdVenta
                    AND df.IdProducto = @IdProducto
              ))
        )
        """;

    private const string DetailTotalsCte = """
        ,
        SaleDetailTotals AS
        (
            SELECT
                v.IdVenta,
                SUM(d.PrecioUnitario * d.Cantidad - ISNULL(d.Descuento, 0) + ISNULL(d.Impuesto, 0)) AS Total,
                SUM(d.PrecioUnitario * d.Cantidad - ISNULL(d.Descuento, 0)) AS Subtotal,
                SUM(ISNULL(d.Impuesto, 0)) AS Tax,
                SUM(ISNULL(d.CostoUnitario, 0) * ISNULL(d.CantidadBase, d.Cantidad)) AS Cost,
                SUM(ISNULL(d.CantidadBase, d.Cantidad)) AS Items
            FROM FilteredSales v
            INNER JOIN dbo.T_DetalleVenta d
                ON d.TenantId = @TenantId
               AND d.IdVenta = v.IdVenta
            GROUP BY v.IdVenta
        )
        ,
        CreditTotals AS
        (
            SELECT
                v.IdVenta,
                SUM(d.PrecioUnitario * d.Cantidad - ISNULL(d.Descuento, 0) + ISNULL(d.Impuesto, 0)) AS Total,
                SUM(d.PrecioUnitario * d.Cantidad - ISNULL(d.Descuento, 0)) AS Subtotal,
                SUM(ISNULL(d.Impuesto, 0)) AS Tax,
                SUM(ISNULL(dv.CostoUnitario, 0) * ISNULL(d.CantidadBase, d.Cantidad)) AS Cost,
                SUM(ISNULL(d.CantidadBase, d.Cantidad)) AS Items
            FROM FilteredSales v
            INNER JOIN dbo.T_NotaCredito nc
                ON nc.TenantId = @TenantId
               AND nc.IdVenta = v.IdVenta
               AND ISNULL(nc.Estado, N'') <> N'ANULADA'
            INNER JOIN dbo.T_NotaCreditoDetalle d
                ON d.TenantId = nc.TenantId
               AND d.IdNotaCredito = nc.IdNotaCredito
            LEFT JOIN dbo.T_DetalleVenta dv
                ON dv.TenantId = d.TenantId
               AND dv.IdDetalleVenta = d.IdDetalleVenta
            GROUP BY v.IdVenta
        )
        ,
        DetailTotals AS
        (
            SELECT
                s.IdVenta,
                s.Total - ISNULL(c.Total, 0) AS Total,
                s.Subtotal - ISNULL(c.Subtotal, 0) AS Subtotal,
                s.Tax - ISNULL(c.Tax, 0) AS Tax,
                s.Cost - ISNULL(c.Cost, 0) AS Cost,
                s.Items - ISNULL(c.Items, 0) AS Items
            FROM SaleDetailTotals s
            LEFT JOIN CreditTotals c ON c.IdVenta = s.IdVenta
        )
        """;

    public async Task<SalesReportResult> GetAsync(
        int tenantId,
        int idTienda,
        int? idUser,
        SalesReportFilter filter,
        CancellationToken cancellationToken)
    {
        var parameters = new
        {
            TenantId = tenantId,
            IdTienda = idTienda,
            IdUser = idUser,
            filter.From,
            filter.To,
            filter.IdVendedor,
            filter.IdCliente,
            filter.IdMetodoPago,
            filter.IdProducto,
            filter.Estado,
            GroupBy = filter.GroupBy.ToString()
        };

        var summarySql = $"""
            {FilteredSalesCte}
            {DetailTotalsCte}
            ,
            PaymentTotals AS
            (
                SELECT
                    v.IdVenta,
                    SUM(ISNULL(p.Monto, 0)) AS Paid
                FROM FilteredSales v
                LEFT JOIN dbo.T_PagosVenta p
                    ON p.TenantId = @TenantId
                   AND p.IdVenta = v.IdVenta
                GROUP BY v.IdVenta
            )
            SELECT
                COUNT(*) AS SaleCount,
                ISNULL(SUM(dt.Total), 0) AS Total,
                ISNULL(SUM(dt.Subtotal), 0) AS Subtotal,
                ISNULL(SUM(dt.Tax), 0) AS Tax,
                ISNULL(SUM(ISNULL(pt.Paid, 0) - ISNULL(ct.Total, 0)), 0) AS Paid,
                ISNULL(SUM(dt.Items), 0) AS Items,
                ISNULL(SUM(dt.Cost), 0) AS Cost
            FROM FilteredSales v
            LEFT JOIN DetailTotals dt ON dt.IdVenta = v.IdVenta
            LEFT JOIN CreditTotals ct ON ct.IdVenta = v.IdVenta
            LEFT JOIN PaymentTotals pt ON pt.IdVenta = v.IdVenta;
            """;

        var trendSql = $"""
            {FilteredSalesCte}
            {DetailTotalsCte}
            ,
            PeriodTotals AS
            (
                SELECT
                    CASE @GroupBy
                        WHEN N'Week' THEN DATEADD(week, DATEDIFF(week, 0, v.CreationDate), 0)
                        WHEN N'Month' THEN DATEFROMPARTS(YEAR(v.CreationDate), MONTH(v.CreationDate), 1)
                        ELSE CAST(v.CreationDate AS date)
                    END AS Period,
                    v.IdVenta,
                    ISNULL(dt.Total, 0) AS Total
                FROM FilteredSales v
                LEFT JOIN DetailTotals dt ON dt.IdVenta = v.IdVenta
            )
            SELECT
                Period,
                SUM(Total) AS Total,
                COUNT(*) AS SaleCount
            FROM PeriodTotals
            GROUP BY Period
            ORDER BY Period;
            """;

        var sellersSql = $"""
            {FilteredSalesCte}
            {DetailTotalsCte}
            ,
            SellerTotals AS
            (
                SELECT
                    v.IdVendedor,
                    SUM(ISNULL(dt.Total, 0)) AS Total,
                    COUNT(*) AS SaleCount,
                    SUM(ISNULL(dt.Items, 0)) AS Quantity
                FROM FilteredSales v
                LEFT JOIN DetailTotals dt ON dt.IdVenta = v.IdVenta
                GROUP BY v.IdVendedor
            )
            SELECT
                COALESCE(CAST(s.IdVendedor AS NVARCHAR(20)), N'') AS [Key],
                COALESCE(
                    NULLIF(LTRIM(RTRIM(COALESCE(vd.Nombre, N'') + N' ' + COALESCE(vd.Apellido, N''))), N''),
                    vd.NumeroDocumento,
                    N'-') AS Label,
                ISNULL(s.Total, 0) AS Total,
                s.SaleCount,
                ISNULL(s.Quantity, 0) AS Quantity
            FROM SellerTotals s
            LEFT JOIN dbo.T_Vendedor vd
                ON vd.IdVendedor = s.IdVendedor
               AND vd.TenantId = @TenantId
            ORDER BY Total DESC;
            """;

        var paymentsSql = $"""
            {FilteredSalesCte}
            ,
            PaymentMovements AS
            (
                SELECT
                    p.IdMetodoPago,
                    p.Monto AS Amount,
                    v.IdVenta
                FROM FilteredSales v
                INNER JOIN dbo.T_PagosVenta p
                    ON p.TenantId = @TenantId
                   AND p.IdVenta = v.IdVenta
                UNION ALL
                SELECT
                    nc.IdMetodoPago,
                    -(d.PrecioUnitario * d.Cantidad - ISNULL(d.Descuento, 0) + ISNULL(d.Impuesto, 0)) AS Amount,
                    v.IdVenta
                FROM FilteredSales v
                INNER JOIN dbo.T_NotaCredito nc
                    ON nc.TenantId = @TenantId
                   AND nc.IdVenta = v.IdVenta
                   AND ISNULL(nc.Estado, N'') <> N'ANULADA'
                INNER JOIN dbo.T_NotaCreditoDetalle d
                    ON d.TenantId = nc.TenantId
                   AND d.IdNotaCredito = nc.IdNotaCredito
                WHERE nc.IdMetodoPago IS NOT NULL
            )
            SELECT
                COALESCE(CAST(pm.IdMetodoPago AS NVARCHAR(20)), N'') AS [Key],
                COALESCE(mp.Nombre, N'-') AS Label,
                SUM(pm.Amount) AS Total,
                COUNT(DISTINCT pm.IdVenta) AS SaleCount,
                CAST(0 AS DECIMAL(18, 4)) AS Quantity
            FROM PaymentMovements pm
            LEFT JOIN dbo.T_MetodoPago mp
                ON mp.IdMetodoPago = pm.IdMetodoPago
            GROUP BY pm.IdMetodoPago, mp.Nombre
            ORDER BY Total DESC;
            """;

        var productsSql = $"""
            {FilteredSalesCte}
            ,
            ProductMovements AS
            (
                SELECT
                    d.IdProducto,
                    COALESCE(NULLIF(LTRIM(RTRIM(d.NombreProducto)), N''), N'-') AS Label,
                    d.PrecioUnitario * d.Cantidad - ISNULL(d.Descuento, 0) + ISNULL(d.Impuesto, 0) AS Amount,
                    ISNULL(d.CantidadBase, d.Cantidad) AS Quantity,
                    v.IdVenta
                FROM FilteredSales v
                INNER JOIN dbo.T_DetalleVenta d
                    ON d.TenantId = @TenantId
                   AND d.IdVenta = v.IdVenta
                UNION ALL
                SELECT
                    d.IdProducto,
                    COALESCE(NULLIF(LTRIM(RTRIM(d.NombreProducto)), N''), N'-') AS Label,
                    -(d.PrecioUnitario * d.Cantidad - ISNULL(d.Descuento, 0) + ISNULL(d.Impuesto, 0)) AS Amount,
                    -ISNULL(d.CantidadBase, d.Cantidad) AS Quantity,
                    v.IdVenta
                FROM FilteredSales v
                INNER JOIN dbo.T_NotaCredito nc
                    ON nc.TenantId = @TenantId
                   AND nc.IdVenta = v.IdVenta
                   AND ISNULL(nc.Estado, N'') <> N'ANULADA'
                INNER JOIN dbo.T_NotaCreditoDetalle d
                    ON d.TenantId = nc.TenantId
                   AND d.IdNotaCredito = nc.IdNotaCredito
            )
            SELECT TOP (10)
                CAST(pm.IdProducto AS NVARCHAR(20)) AS [Key],
                pm.Label,
                SUM(pm.Amount) AS Total,
                COUNT(DISTINCT pm.IdVenta) AS SaleCount,
                SUM(pm.Quantity) AS Quantity
            FROM ProductMovements pm
            GROUP BY pm.IdProducto, pm.Label
            HAVING SUM(pm.Amount) <> 0 OR SUM(pm.Quantity) <> 0
            ORDER BY Total DESC;
            """;

        var usersSql = $"""
            {FilteredSalesCte}
            {DetailTotalsCte}
            ,
            UserTotals AS
            (
                SELECT
                    v.IdUserAction,
                    SUM(ISNULL(dt.Total, 0)) AS Total,
                    COUNT(*) AS SaleCount,
                    SUM(ISNULL(dt.Items, 0)) AS Quantity
                FROM FilteredSales v
                LEFT JOIN DetailTotals dt ON dt.IdVenta = v.IdVenta
                GROUP BY v.IdUserAction
            )
            SELECT
                COALESCE(CAST(u.IdUser AS NVARCHAR(20)), N'') AS [Key],
                COALESCE(NULLIF(LTRIM(RTRIM(u.UserName)), N''), N'-') AS Label,
                ISNULL(ut.Total, 0) AS Total,
                ut.SaleCount,
                ISNULL(ut.Quantity, 0) AS Quantity
            FROM UserTotals ut
            LEFT JOIN dbo.T_User u
                ON u.IdUser = ut.IdUserAction
               AND u.TenantId = @TenantId
            ORDER BY Total DESC;
            """;

        var summaryRow = await session.Connection.QuerySingleAsync<SummaryRow>(
            session.Command(summarySql, parameters, cancellationToken));
        var trendRows = await session.Connection.QueryAsync<TrendRow>(
            session.Command(trendSql, parameters, cancellationToken));
        var sellerRows = await session.Connection.QueryAsync<GroupRow>(
            session.Command(sellersSql, parameters, cancellationToken));
        var paymentRows = await session.Connection.QueryAsync<GroupRow>(
            session.Command(paymentsSql, parameters, cancellationToken));
        var productRows = await session.Connection.QueryAsync<GroupRow>(
            session.Command(productsSql, parameters, cancellationToken));
        var userRows = await session.Connection.QueryAsync<GroupRow>(
            session.Command(usersSql, parameters, cancellationToken));

        var summary = new SalesReportSummary(
            summaryRow.SaleCount,
            summaryRow.Total,
            summaryRow.Subtotal,
            summaryRow.Tax,
            summaryRow.Paid,
            summaryRow.Total - summaryRow.Paid,
            summaryRow.SaleCount > 0
                ? decimal.Round(
                    summaryRow.Total / summaryRow.SaleCount,
                    2,
                    MidpointRounding.AwayFromZero)
                : 0m,
            summaryRow.Items,
            summaryRow.Cost,
            summaryRow.Subtotal - summaryRow.Cost);

        return new SalesReportResult(
            summary,
            trendRows
                .Select(row => new SalesReportTrendPoint(
                    DateOnly.FromDateTime(row.Period),
                    row.Total,
                    row.SaleCount))
                .ToList(),
            MapGroups(sellerRows),
            MapGroups(paymentRows),
            MapGroups(productRows),
            MapGroups(userRows));
    }

    public async Task<IReadOnlyList<SalesReportUserOption>> GetUsersAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                IdUser AS Id,
                ISNULL(UserName, N'') AS UserName
            FROM dbo.T_User
            WHERE TenantId = @TenantId
              AND Active = 1
            ORDER BY UserName, IdUser;
            """;

        var rows = await session.Connection.QueryAsync<SalesReportUserOption>(
            session.Command(sql, new { TenantId = tenantId }, cancellationToken));
        return rows.ToList();
    }

    private static IReadOnlyList<SalesReportGroupItem> MapGroups(IEnumerable<GroupRow> rows)
        => rows
            .Select(row => new SalesReportGroupItem(
                row.Key,
                row.Label,
                row.Total,
                row.SaleCount,
                row.Quantity,
                0m))
            .ToList();

    private sealed record SummaryRow(
        int SaleCount,
        decimal Total,
        decimal Subtotal,
        decimal Tax,
        decimal Paid,
        decimal Items,
        decimal Cost);

    private sealed record TrendRow(
        DateTime Period,
        decimal Total,
        int SaleCount);

    private sealed record GroupRow(
        string Key,
        string Label,
        decimal Total,
        int SaleCount,
        decimal Quantity);
}
