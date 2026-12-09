using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Gastos;
using Sbx.Application.Reports;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Reports;

public sealed class GastoReportRepository(IDbSession session) : IGastoReportRepository
{
    private const string FilteredCte = """
        ;WITH Filtered AS
        (
            SELECT
                g.IdGasto AS Id,
                g.IdTienda,
                g.IdCategoriaGasto,
                g.IdSubcategoriaGasto,
                g.IdDetalleGasto,
                g.FechaGasto AS Fecha,
                ISNULL(g.Categoria, N'') AS Category,
                ISNULL(g.Subcategoria, N'') AS Subcategory,
                ISNULL(g.Detalle, N'') AS Detail,
                g.IdProveedor,
                pr.NombreRazonSocial AS SupplierName,
                g.Referencia AS Reference,
                ISNULL(g.ValorGasto, 0) AS Amount,
                ISNULL(g.Estado, N'REGISTRADO') AS State,
                ISNULL(g.IdUserAction, 0) AS IdUser,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(COALESCE(u.Name, N'') + N' ' + COALESCE(u.LastName, N''))), N''),
                    u.UserName,
                    N'') AS UserName,
                ISNULL(g.CreationDate, SYSUTCDATETIME()) AS CreatedAt,
                g.AnuladoAt AS VoidedAt,
                g.AnuladoBy AS VoidedBy,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(COALESCE(vu.Name, N'') + N' ' + COALESCE(vu.LastName, N''))), N''),
                    vu.UserName,
                    N'') AS VoidedByName,
                g.AnulacionMotivo AS VoidReason
            FROM dbo.T_Gastos g
            LEFT JOIN dbo.T_Proveedores pr
                ON pr.IdProveedor = g.IdProveedor
               AND pr.TenantId = g.TenantId
            LEFT JOIN dbo.T_User u
                ON u.IdUser = g.IdUserAction
               AND u.TenantId = g.TenantId
            LEFT JOIN dbo.T_User vu
                ON vu.IdUser = g.AnuladoBy
               AND vu.TenantId = g.TenantId
            WHERE g.TenantId = @TenantId
              AND g.IdTienda = @idTienda
              AND (@idUser IS NULL OR g.IdUserAction = @idUser)
              AND g.FechaGasto >= @from
              AND g.FechaGasto < DATEADD(day, 1, @to)
              AND (@idCategoriaGasto IS NULL OR g.IdCategoriaGasto = @idCategoriaGasto)
              AND (@idSubcategoriaGasto IS NULL OR g.IdSubcategoriaGasto = @idSubcategoriaGasto)
              AND (@idProveedor IS NULL OR g.IdProveedor = @idProveedor)
              AND (@state IS NULL OR g.Estado = @state)
              AND (
                    @term IS NULL
                    OR ISNULL(g.Detalle, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(g.Referencia, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(g.Categoria, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(g.Subcategoria, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(pr.NombreRazonSocial, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(pr.NumeroDocumento, N'') LIKE N'%' + @term + N'%'
              )
        )
        """;

    public async Task<GastoReportResult> GetAsync(
        int idTienda,
        int? idUser,
        GastoReportFilter filter,
        CancellationToken cancellationToken)
    {
        var parameters = new
        {
            idTienda,
            idUser,
            from = filter.From,
            to = filter.To,
            filter.IdCategoriaGasto,
            filter.IdSubcategoriaGasto,
            filter.IdProveedor,
            state = filter.Estado,
            term = filter.Term
        };

        var summarySql = $"""
            {FilteredCte}
            SELECT
                COUNT(*) AS [Count],
                ISNULL(SUM(Amount), 0) AS Total,
                CASE WHEN COUNT(*) = 0 THEN 0 ELSE ISNULL(SUM(Amount), 0) / COUNT(*) END AS Average,
                ISNULL(SUM(CASE WHEN State = N'ANULADO' THEN Amount ELSE 0 END), 0) AS VoidedTotal
            FROM Filtered;
            """;

        var categorySql = $"""
            {FilteredCte}
            SELECT
                CASE WHEN LTRIM(RTRIM(Category)) = N'' THEN N'Sin categoría' ELSE Category END AS Label,
                COUNT(*) AS [Count],
                ISNULL(SUM(Amount), 0) AS Total
            FROM Filtered
            GROUP BY CASE WHEN LTRIM(RTRIM(Category)) = N'' THEN N'Sin categoría' ELSE Category END
            ORDER BY Total DESC, Label;
            """;

        var subcategorySql = $"""
            {FilteredCte}
            SELECT
                CASE WHEN LTRIM(RTRIM(Subcategory)) = N'' THEN N'Sin subcategoría' ELSE Subcategory END AS Label,
                COUNT(*) AS [Count],
                ISNULL(SUM(Amount), 0) AS Total
            FROM Filtered
            GROUP BY CASE WHEN LTRIM(RTRIM(Subcategory)) = N'' THEN N'Sin subcategoría' ELSE Subcategory END
            ORDER BY Total DESC, Label;
            """;

        var subcategoryDetailSql = $"""
            {FilteredCte}
            SELECT
                CASE WHEN LTRIM(RTRIM(Category)) = N'' THEN N'Sin categoría' ELSE Category END AS Category,
                CASE WHEN LTRIM(RTRIM(Subcategory)) = N'' THEN N'Sin subcategoría' ELSE Subcategory END AS Subcategory,
                CASE WHEN LTRIM(RTRIM(Detail)) = N'' THEN N'Sin detalle' ELSE Detail END AS Detail,
                COUNT(*) AS [Count],
                ISNULL(SUM(Amount), 0) AS Total
            FROM Filtered
            GROUP BY
                CASE WHEN LTRIM(RTRIM(Category)) = N'' THEN N'Sin categoría' ELSE Category END,
                CASE WHEN LTRIM(RTRIM(Subcategory)) = N'' THEN N'Sin subcategoría' ELSE Subcategory END,
                CASE WHEN LTRIM(RTRIM(Detail)) = N'' THEN N'Sin detalle' ELSE Detail END
            ORDER BY Category, Subcategory, Total DESC, Detail;
            """;

        var supplierSql = $"""
            {FilteredCte}
            SELECT
                CASE WHEN LTRIM(RTRIM(ISNULL(SupplierName, N''))) = N'' THEN N'Sin proveedor' ELSE SupplierName END AS Label,
                COUNT(*) AS [Count],
                ISNULL(SUM(Amount), 0) AS Total
            FROM Filtered
            GROUP BY CASE WHEN LTRIM(RTRIM(ISNULL(SupplierName, N''))) = N'' THEN N'Sin proveedor' ELSE SupplierName END
            ORDER BY Total DESC, Label;
            """;

        var monthSql = $"""
            {FilteredCte}
            SELECT
                CAST(DATEFROMPARTS(YEAR(Fecha), MONTH(Fecha), 1) AS DATE) AS Period,
                COUNT(*) AS [Count],
                ISNULL(SUM(Amount), 0) AS Total
            FROM Filtered
            GROUP BY YEAR(Fecha), MONTH(Fecha)
            ORDER BY Period;
            """;

        var detailSql = $"""
            {FilteredCte}
            SELECT *
            FROM Filtered
            ORDER BY Fecha DESC, Id DESC;
            """;

        var summaryRow = await session.Connection.QuerySingleAsync<GastoReportSummaryRow>(
            session.Command(summarySql, parameters, cancellationToken));
        var categoryRows = await session.Connection.QueryAsync<GastoReportGroupRow>(
            session.Command(categorySql, parameters, cancellationToken));
        var subcategoryRows = await session.Connection.QueryAsync<GastoReportGroupRow>(
            session.Command(subcategorySql, parameters, cancellationToken));
        var detailRows = await session.Connection.QueryAsync<GastoReportDetailRow>(
            session.Command(subcategoryDetailSql, parameters, cancellationToken));
        var supplierRows = await session.Connection.QueryAsync<GastoReportGroupRow>(
            session.Command(supplierSql, parameters, cancellationToken));
        var monthRows = await session.Connection.QueryAsync<GastoReportPeriodRow>(
            session.Command(monthSql, parameters, cancellationToken));
        var details = await session.Connection.QueryAsync<GastoDto>(
            session.Command(detailSql, parameters, cancellationToken));

        var total = summaryRow.Total;
        return new GastoReportResult(
            new GastoReportSummary(
                summaryRow.Count,
                total,
                summaryRow.Average,
                summaryRow.VoidedTotal),
            MapGroups(categoryRows, total),
            MapGroups(subcategoryRows, total),
            MapDetails(detailRows, total),
            MapGroups(supplierRows, total),
            monthRows
                .Select(row => new GastoReportPeriodItem(
                    DateOnly.FromDateTime(row.Period),
                    row.Count,
                    row.Total))
                .ToList(),
            details.ToList());
    }

    public async Task<IReadOnlyList<GastoReportLookupOption>> GetCategoriesAsync(
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdCategoriaGasto AS Id, ISNULL(Nombre, N'') AS Name
            FROM dbo.T_GastosCategorias
            WHERE Activo = 1
            ORDER BY Orden, Nombre;
            """;

        var rows = await session.Connection.QueryAsync<GastoReportLookupOption>(
            session.Command(sql, null, cancellationToken));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<GastoReportLookupOption>> GetSubcategoriesAsync(
        int idCategoriaGasto,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT IdSubcategoriaGasto AS Id, ISNULL(Nombre, N'') AS Name
            FROM dbo.T_GastosSubcategorias
            WHERE IdCategoriaGasto = @idCategoriaGasto
              AND Activo = 1
            ORDER BY Orden, Nombre;
            """;

        var rows = await session.Connection.QueryAsync<GastoReportLookupOption>(
            session.Command(sql, new { idCategoriaGasto }, cancellationToken));
        return rows.ToList();
    }

    public async Task<IReadOnlyList<GastoReportSupplierOption>> SearchSuppliersAsync(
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

        var rows = await session.Connection.QueryAsync<GastoReportSupplierOption>(
            session.Command(sql, new { term, take }, cancellationToken));
        return rows.ToList();
    }

    private static IReadOnlyList<GastoReportGroupItem> MapGroups(
        IEnumerable<GastoReportGroupRow> rows,
        decimal total)
        => rows
            .Select(row => new GastoReportGroupItem(
                row.Label,
                row.Count,
                row.Total,
                total <= 0m
                    ? 0m
                    : decimal.Round(row.Total / total * 100m, 2, MidpointRounding.AwayFromZero)))
            .ToList();

    private static IReadOnlyList<GastoReportDetailItem> MapDetails(
        IEnumerable<GastoReportDetailRow> rows,
        decimal total)
        => rows
            .Select(row => new GastoReportDetailItem(
                row.Category,
                row.Subcategory,
                row.Detail,
                row.Count,
                row.Total,
                total <= 0m
                    ? 0m
                    : decimal.Round(row.Total / total * 100m, 2, MidpointRounding.AwayFromZero)))
            .ToList();

    private sealed class GastoReportSummaryRow
    {
        public int Count { get; set; }
        public decimal Total { get; set; }
        public decimal Average { get; set; }
        public decimal VoidedTotal { get; set; }
    }

    private sealed class GastoReportGroupRow
    {
        public string Label { get; set; } = string.Empty;
        public int Count { get; set; }
        public decimal Total { get; set; }
    }

    private sealed class GastoReportDetailRow
    {
        public string Category { get; set; } = string.Empty;
        public string Subcategory { get; set; } = string.Empty;
        public string Detail { get; set; } = string.Empty;
        public int Count { get; set; }
        public decimal Total { get; set; }
    }

    private sealed class GastoReportPeriodRow
    {
        public DateTime Period { get; set; }
        public int Count { get; set; }
        public decimal Total { get; set; }
    }
}
