using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Inventory;

public sealed class KardexRepository(IDbSession session) : IKardexRepository
{
    public async Task<InventoryKardexResult> GetKardexAsync(
        int tenantId,
        int idTienda,
        int idProducto,
        DateTime? from,
        DateTime? to,
        bool ascending,
        int maxRows,
        CancellationToken cancellationToken)
    {
        if (maxRows <= 0)
        {
            maxRows = 5000;
        }

        const string productSql = """
            SELECT
                p.IdProducto,
                ISNULL(p.Nombre, N'') AS ProductName,
                p.Sku,
                p.CodigoBarras AS Barcode,
                ISNULL(u.Nombre, N'Unidad') AS UnitName,
                CAST(ISNULL(p.EsInventariable, 0) AS BIT) AS IsInventoryTracked,
                CAST(ISNULL(p.Activo, 0) AS BIT) AS Activo
            FROM dbo.T_Productos p
            LEFT JOIN dbo.T_UnidadMedida u
                ON u.IdUnidadMedida = p.IdUnidadMedida
            WHERE p.TenantId = @TenantId
              AND p.IdProducto = @idProducto;
            """;

        var product = await session.Connection.QuerySingleOrDefaultAsync<KardexProductRow>(
            session.Command(productSql, new { tenantId, idProducto }, cancellationToken))
            ?? throw new InvalidOperationException("El producto no existe.");

        var openingBalance = from is null
            ? 0m
            : await session.Connection.QuerySingleAsync<decimal>(
                session.Command(
                    $"""
                    SELECT ISNULL(SUM(
                        CASE WHEN x.Tipo = N'Entrada' THEN x.CantidadBase ELSE -x.CantidadBase END
                    ), 0)
                    FROM ({InventoryMovementSql.Union}) x
                    WHERE x.IdProducto = @idProducto
                      AND x.CreationDate < @from;
                    """,
                    new
                    {
                        tenantId,
                        idTienda,
                        idProducto,
                        from,
                        includeInactive = 1
                    },
                    cancellationToken));

        var totals = await session.Connection.QuerySingleAsync<KardexTotalsRow>(
            session.Command(
                $"""
                SELECT
                    ISNULL(SUM(CASE WHEN x.Tipo = N'Entrada' THEN x.CantidadBase ELSE 0 END), 0) AS TotalEntries,
                    ISNULL(SUM(CASE WHEN x.Tipo = N'Salida' THEN x.CantidadBase ELSE 0 END), 0) AS TotalOutputs,
                    MAX(x.CreationDate) AS LastMovementAt
                FROM ({InventoryMovementSql.Union}) x
                WHERE x.IdProducto = @idProducto
                  AND (@from IS NULL OR x.CreationDate >= @from)
                  AND (@to IS NULL OR x.CreationDate < DATEADD(day, 1, @to));
                """,
                new
                {
                    tenantId,
                    idTienda,
                    idProducto,
                    from,
                    to,
                    includeInactive = 1
                },
                cancellationToken));

        const string movementSql = """
            ;WITH movements AS
            (
                SELECT
                    x.Tipo,
                    x.IdMovimiento,
                    x.CreationDate,
                    x.IdProducto,
                    x.Producto,
                    x.Barcode,
                    x.CodigoLote,
                    x.FechaVencimiento,
                    x.Cantidad,
                    x.CostoUnitario,
                    x.TipoDocumento,
                    x.NumFactura,
                    x.Comentario,
                    x.Usuario,
                    x.Proveedor,
                    x.PresentationName,
                    x.FactorPresentacion,
                    x.CantidadPresentacion,
                    x.CantidadBase,
                    SUM(CASE WHEN x.Tipo = N'Entrada' THEN x.CantidadBase ELSE -x.CantidadBase END)
                        OVER (ORDER BY x.CreationDate, x.IdMovimiento, x.Tipo
                              ROWS BETWEEN UNBOUNDED PRECEDING AND CURRENT ROW) AS RunningBalance
                FROM ({0}) x
                WHERE x.IdProducto = @idProducto
                  AND (@from IS NULL OR x.CreationDate >= @from)
                  AND (@to IS NULL OR x.CreationDate < DATEADD(day, 1, @to))
            )
            SELECT TOP (@take)
                Tipo,
                IdMovimiento,
                CreationDate,
                IdProducto,
                Producto,
                Barcode,
                CodigoLote,
                FechaVencimiento,
                Cantidad,
                CostoUnitario,
                TipoDocumento,
                NumFactura,
                Comentario,
                Usuario,
                Proveedor,
                PresentationName,
                FactorPresentacion,
                CantidadPresentacion,
                CantidadBase,
                RunningBalance + @openingBalance AS Saldo
            FROM
            (
                SELECT TOP (@take)
                    *
                FROM movements
                ORDER BY CreationDate DESC, IdMovimiento DESC, Tipo DESC
            ) recent
            ORDER BY recent.CreationDate ASC, recent.IdMovimiento ASC, recent.Tipo ASC;
            """;

        var take = maxRows + 1;
        var rows = (await session.Connection.QueryAsync<KardexMovementRow>(
            session.Command(
                string.Format(movementSql, InventoryMovementSql.Union),
                new
                {
                    tenantId,
                    idTienda,
                    idProducto,
                    from,
                    to,
                    includeInactive = 1,
                    openingBalance,
                    take
                },
                cancellationToken))).ToList();

        var truncated = rows.Count > maxRows;
        if (truncated)
        {
            rows = rows.Skip(rows.Count - maxRows).ToList();
        }

        if (!ascending)
        {
            rows.Reverse();
        }

        var currentStock = await session.Connection.QuerySingleAsync<decimal>(
            session.Command(
                """
                SELECT ISNULL(SUM(Cantidad), 0)
                FROM dbo.T_StockActual
                WHERE TenantId = @TenantId
                  AND IdTienda = @idTienda
                  AND IdProducto = @idProducto;
                """,
                new { tenantId, idTienda, idProducto },
                cancellationToken));

        var closingBalance = decimal.Round(
            openingBalance + totals.TotalEntries - totals.TotalOutputs,
            4,
            MidpointRounding.AwayFromZero);

        return new InventoryKardexResult(
            product.IdProducto,
            product.ProductName,
            product.Sku,
            product.Barcode,
            product.UnitName,
            product.IsInventoryTracked,
            product.Activo,
            currentStock,
            decimal.Round(openingBalance, 4, MidpointRounding.AwayFromZero),
            decimal.Round(totals.TotalEntries, 4, MidpointRounding.AwayFromZero),
            decimal.Round(totals.TotalOutputs, 4, MidpointRounding.AwayFromZero),
            closingBalance,
            totals.LastMovementAt,
            truncated,
            rows.Select(row => new InventoryKardexItem(
                Enum.Parse<StockMovementType>(row.Tipo, ignoreCase: true),
                row.IdMovimiento,
                row.CreationDate,
                string.IsNullOrWhiteSpace(row.NumFactura)
                    ? row.IdMovimiento.ToString()
                    : row.NumFactura!,
                string.IsNullOrWhiteSpace(row.TipoDocumento) ? "-" : row.TipoDocumento!,
                BuildDescription(row),
                row.CodigoLote,
                row.FechaVencimiento is null
                    ? null
                    : DateOnly.FromDateTime(row.FechaVencimiento.Value),
                row.CantidadBase,
                row.CantidadPresentacion,
                row.PresentationName,
                row.FactorPresentacion,
                row.CostoUnitario,
                row.Usuario,
                string.IsNullOrWhiteSpace(row.Proveedor) ? null : row.Proveedor,
                string.Equals(row.Tipo, "Entrada", StringComparison.OrdinalIgnoreCase)
                    ? row.CantidadBase
                    : 0m,
                string.Equals(row.Tipo, "Salida", StringComparison.OrdinalIgnoreCase)
                    ? row.CantidadBase
                    : 0m,
                decimal.Round(row.Saldo, 4, MidpointRounding.AwayFromZero))).ToList());
    }

    private static string BuildDescription(KardexMovementRow row)
    {
        if (!string.IsNullOrWhiteSpace(row.Comentario))
        {
            return row.Comentario!;
        }

        if (!string.IsNullOrWhiteSpace(row.Proveedor))
        {
            return row.Proveedor!;
        }

        return string.IsNullOrWhiteSpace(row.TipoDocumento) ? "-" : row.TipoDocumento!;
    }

    private sealed record KardexProductRow(
        int IdProducto,
        string ProductName,
        string? Sku,
        string? Barcode,
        string UnitName,
        bool IsInventoryTracked,
        bool Activo);

    private sealed record KardexTotalsRow(
        decimal TotalEntries,
        decimal TotalOutputs,
        DateTime? LastMovementAt);

    private sealed record KardexMovementRow(
        string Tipo,
        int IdMovimiento,
        DateTime CreationDate,
        int IdProducto,
        string Producto,
        string Barcode,
        string? CodigoLote,
        DateTime? FechaVencimiento,
        decimal Cantidad,
        decimal CostoUnitario,
        string? TipoDocumento,
        string? NumFactura,
        string? Comentario,
        string Usuario,
        string? Proveedor,
        string? PresentationName,
        decimal FactorPresentacion,
        decimal CantidadPresentacion,
        decimal CantidadBase,
        decimal Saldo);
}
