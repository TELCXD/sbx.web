using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Inventory;

public sealed class InventoryStockRepository(IDbSession session) : IInventoryStockRepository
{
    public async Task<IReadOnlyList<InventoryStockSummaryItem>> GetStockSummaryAsync(
        int tenantId,
        int idTienda,
        string? term,
        int? idProducto,
        CancellationToken cancellationToken)
    {
        const string sql = """
            ;WITH ProductBase AS
            (
                SELECT
                    p.IdProducto,
                    p.Sku,
                    p.CodigoBarras AS Barcode,
                    ISNULL(p.Nombre, N'') AS ProductName,
                    ISNULL(p.TipoVenta, N'UNIDAD') AS SaleType,
                    CAST(CASE WHEN EXISTS
                    (
                        SELECT 1
                        FROM dbo.T_ProductoPresentaciones pp
                        WHERE pp.TenantId = p.TenantId
                          AND pp.IdProducto = p.IdProducto
                          AND pp.Activo = 1
                          AND pp.FactorBase > 1
                    ) THEN 1 ELSE 0 END AS BIT) AS HasConversion,
                    ISNULL(u.Nombre, N'Unidad') AS UnitName,
                    principal.Nombre AS PrincipalPresentationName,
                    ISNULL(principal.FactorBase, 1) AS PrincipalFactor
                FROM dbo.T_Productos p
                LEFT JOIN dbo.T_UnidadMedida u
                    ON u.IdUnidadMedida = p.IdUnidadMedida
                OUTER APPLY
                (
                    SELECT TOP (1)
                        pp.Nombre,
                        pp.FactorBase
                    FROM dbo.T_ProductoPresentaciones pp
                    WHERE pp.TenantId = p.TenantId
                      AND pp.IdProducto = p.IdProducto
                      AND pp.Activo = 1
                    ORDER BY pp.EsPrincipal DESC, pp.FactorBase DESC, pp.EsBase DESC, pp.Orden DESC, pp.IdPresentacion DESC
                ) principal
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
            ),
            StockTotals AS
            (
                SELECT
                    s.IdProducto,
                    ISNULL(SUM(s.Cantidad), 0) AS Stock
                FROM dbo.T_StockActual s
                WHERE s.TenantId = @TenantId
                  AND s.IdTienda = @IdTienda
                GROUP BY s.IdProducto
            )
            SELECT
                b.IdProducto,
                b.Sku,
                b.ProductName,
                b.SaleType,
                b.HasConversion,
                b.UnitName,
                ISNULL(st.Stock, 0) AS Stock,
                b.PrincipalPresentationName,
                b.PrincipalFactor,
                b.Barcode
            FROM ProductBase b
            LEFT JOIN StockTotals st
                ON st.IdProducto = b.IdProducto
            ORDER BY
                CASE
                    WHEN b.SaleType = N'PESO' THEN 3
                    WHEN b.HasConversion = 1 THEN 2
                    ELSE 1
                END,
                b.ProductName;
            """;

        var rows = await session.Connection.QueryAsync<InventoryStockSummaryItem>(
            session.Command(
                sql,
                new { TenantId = tenantId, IdTienda = idTienda, Term = term, IdProducto = idProducto },
                cancellationToken));
        return rows.ToList();
    }
}
