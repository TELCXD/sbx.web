using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Inventory;

public sealed class InventoryAlertRepository(IDbSession session) : IInventoryAlertRepository
{
    public async Task<InventoryAlertSnapshot> GetAsync(
        int tenantId,
        int idTienda,
        DateTime today,
        InventoryAlertFilter filter,
        CancellationToken cancellationToken)
    {
        const string stockSql = """
            ;WITH StockData AS
            (
                SELECT
                    p.IdProducto,
                    p.Sku,
                    ISNULL(p.CodigoBarras, N'') AS Barcode,
                    ISNULL(p.Nombre, N'') AS Name,
                    ISNULL(SUM(s.Cantidad), 0) AS Stock,
                    ISNULL(p.StockMinimo, 0) AS StockMinimo,
                    ISNULL(p.StockMaximo, 0) AS StockMaximo,
                    CASE
                        WHEN ISNULL(SUM(s.Cantidad), 0) <= 0 THEN N'SIN_STOCK'
                        WHEN ISNULL(p.StockMinimo, 0) > 0
                             AND ISNULL(SUM(s.Cantidad), 0) <= p.StockMinimo THEN N'BAJO_MINIMO'
                        WHEN ISNULL(p.StockMaximo, 0) > 0
                             AND ISNULL(SUM(s.Cantidad), 0) >= p.StockMaximo THEN N'SOBRE_MAXIMO'
                        ELSE N'OK'
                    END AS Status
                FROM dbo.T_Productos p
                LEFT JOIN dbo.T_StockActual s
                    ON s.TenantId = p.TenantId
                   AND s.IdProducto = p.IdProducto
                   AND s.IdTienda = @IdTienda
                WHERE p.TenantId = @TenantId
                  AND p.Activo = 1
                  AND ISNULL(p.EsInventariable, 0) = 1
                  AND (@IdProducto IS NULL OR p.IdProducto = @IdProducto)
                  AND (
                        @Term IS NULL
                        OR @Term = N''
                        OR ISNULL(p.Nombre, N'') LIKE N'%' + @Term + N'%'
                        OR ISNULL(p.Sku, N'') LIKE N'%' + @Term + N'%'
                        OR ISNULL(p.CodigoBarras, N'') LIKE N'%' + @Term + N'%'
                        OR EXISTS (
                            SELECT 1
                            FROM dbo.T_ProductoPresentaciones ppb
                            WHERE ppb.TenantId = p.TenantId
                              AND ppb.IdProducto = p.IdProducto
                              AND ppb.Activo = 1
                              AND ppb.CodigoBarras LIKE N'%' + @Term + N'%')
                  )
                GROUP BY p.IdProducto, p.Sku, p.CodigoBarras, p.Nombre, p.StockMinimo, p.StockMaximo
            )
            SELECT
                IdProducto,
                Sku,
                Barcode,
                Name,
                Stock,
                StockMinimo,
                StockMaximo,
                Status
            FROM StockData
            WHERE Status <> N'OK'
            ORDER BY
                CASE Status
                    WHEN N'SIN_STOCK' THEN 0
                    WHEN N'BAJO_MINIMO' THEN 1
                    ELSE 2
                END,
                Name;
            """;

        const string expirationSql = """
            SELECT
                p.IdProducto,
                p.Sku,
                ISNULL(p.CodigoBarras, N'') AS Barcode,
                ISNULL(p.Nombre, N'') AS Name,
                ISNULL(s.CodigoLote, N'SIN-LOTE') AS Lot,
                CAST(s.FechaVencimiento AS date) AS Expiration,
                DATEDIFF(day, @Today, s.FechaVencimiento) AS DaysRemaining,
                s.Cantidad AS Quantity,
                CASE
                    WHEN s.FechaVencimiento < @Today THEN N'VENCIDO'
                    ELSE N'POR_VENCER'
                END AS Status
            FROM dbo.T_StockActual s
            INNER JOIN dbo.T_Productos p
                ON p.TenantId = s.TenantId
               AND p.IdProducto = s.IdProducto
            WHERE s.TenantId = @TenantId
              AND s.IdTienda = @IdTienda
              AND s.Cantidad > 0
              AND s.FechaVencimiento <> '20991231'
              AND s.FechaVencimiento <= DATEADD(day, @DaysToExpire, @Today)
              AND p.Activo = 1
              AND (@IdProducto IS NULL OR p.IdProducto = @IdProducto)
              AND (
                    @Term IS NULL
                    OR @Term = N''
                    OR ISNULL(p.Nombre, N'') LIKE N'%' + @Term + N'%'
                    OR ISNULL(p.Sku, N'') LIKE N'%' + @Term + N'%'
                    OR ISNULL(p.CodigoBarras, N'') LIKE N'%' + @Term + N'%'
                    OR EXISTS (
                        SELECT 1
                        FROM dbo.T_ProductoPresentaciones ppb
                        WHERE ppb.TenantId = p.TenantId
                          AND ppb.IdProducto = p.IdProducto
                          AND ppb.Activo = 1
                          AND ppb.CodigoBarras LIKE N'%' + @Term + N'%')
                    OR ISNULL(s.CodigoLote, N'') LIKE N'%' + @Term + N'%'
              )
            ORDER BY s.FechaVencimiento, p.Nombre;
            """;

        var parameters = new
        {
            TenantId = tenantId,
            IdTienda = idTienda,
            Today = today,
            filter.DaysToExpire,
            filter.Term,
            filter.IdProducto
        };

        var stockRows = await session.Connection.QueryAsync<StockAlertRow>(
            session.Command(stockSql, parameters, cancellationToken));
        var expirationRows = await session.Connection.QueryAsync<ExpirationAlertRow>(
            session.Command(expirationSql, parameters, cancellationToken));

        return new InventoryAlertSnapshot(
            stockRows
                .Select(row => new StockAlertItem(
                    row.IdProducto,
                    row.Sku,
                    row.Name,
                    row.Stock,
                    row.StockMinimo,
                    row.StockMaximo,
                    row.Status,
                    row.Barcode))
                .ToList(),
            expirationRows
                .Select(row => new ExpirationAlertItem(
                    row.IdProducto,
                    row.Sku,
                    row.Name,
                    row.Lot,
                    DateOnly.FromDateTime(row.Expiration),
                    row.DaysRemaining,
                    row.Quantity,
                    row.Status,
                    row.Barcode))
                .ToList());
    }

    private sealed record StockAlertRow(
        int IdProducto,
        string? Sku,
        string Barcode,
        string Name,
        decimal Stock,
        decimal StockMinimo,
        decimal StockMaximo,
        string Status);

    private sealed record ExpirationAlertRow(
        int IdProducto,
        string? Sku,
        string Barcode,
        string Name,
        string Lot,
        DateTime Expiration,
        int DaysRemaining,
        decimal Quantity,
        string Status);
}
