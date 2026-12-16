using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Inventory;
using Sbx.Domain.Inventory;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Inventory;

public sealed class StockRepository(IDbSession session, IClock clock) : IStockRepository
{
    public async Task<IReadOnlyList<StockLot>> GetLotsAsync(
        int idTienda,
        int idProducto,
        CancellationToken cancellationToken,
        bool includeNonPositive = false)
    {
        const string sql = """
            SELECT
                CodigoLote AS Lot,
                CAST(FechaVencimiento AS datetime) AS Expiration,
                Cantidad AS Available,
                CostoUnitario AS Cost
            FROM dbo.T_StockActual
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdProducto = @idProducto
              AND (@IncludeNonPositive = 1 OR Cantidad > 0)
            ORDER BY CASE WHEN FechaVencimiento = '20991231' THEN 0 ELSE 1 END,
                     FechaVencimiento, CodigoLote
            """;

        var rows = await session.Connection.QueryAsync<StockLotRow>(
            session.Command(
                sql,
                new { idTienda, idProducto, IncludeNonPositive = includeNonPositive },
                cancellationToken));
        return rows
            .Select(row => new StockLot(
                row.Lot,
                DateOnly.FromDateTime(row.Expiration),
                row.Available,
                row.Cost))
            .ToList();
    }

    public async Task<decimal> GetStockAsync(
        int idTienda,
        int idProducto,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT ISNULL(SUM(Cantidad), 0)
            FROM dbo.T_StockActual
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdProducto = @idProducto
            """;

        return await session.Connection.QuerySingleAsync<decimal>(
            session.Command(sql, new { idTienda, idProducto }, cancellationToken));
    }

    public async Task<IReadOnlyDictionary<int, decimal>> GetStockByProductIdsAsync(
        int idTienda,
        IReadOnlyList<int> ids,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return new Dictionary<int, decimal>();
        }

        const string sql = """
            SELECT
                IdProducto AS IdProducto,
                ISNULL(SUM(Cantidad), 0) AS Stock
            FROM dbo.T_StockActual
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdProducto IN @ids
            GROUP BY IdProducto
            """;

        var rows = await session.Connection.QueryAsync<StockByProductRow>(
            session.Command(sql, new { idTienda, ids }, cancellationToken));
        return rows.ToDictionary(row => row.IdProducto, row => row.Stock);
    }

    public async Task<int> GetEntryTypeIdAsync(
        string name,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (1) IdTipoEntrada
            FROM dbo.T_TipoEntrada
            WHERE Nombre = @name
            """;

        var id = await session.Connection.QuerySingleOrDefaultAsync<int?>(
            session.Command(sql, new { name }, cancellationToken));
        return id ?? throw new InvalidOperationException($"No existe el tipo de entrada {name}.");
    }

    public async Task<int> GetExitTypeIdAsync(
        string name,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (1) IdTipoSalida
            FROM dbo.T_TipoSalida
            WHERE Nombre = @name
            """;

        var id = await session.Connection.QuerySingleOrDefaultAsync<int?>(
            session.Command(sql, new { name }, cancellationToken));
        return id ?? throw new InvalidOperationException($"No existe el tipo de salida {name}.");
    }

    public async Task<IReadOnlyList<InventoryMovementTypeOption>> GetMovementTypesAsync(
        StockMovementType tipo,
        CancellationToken cancellationToken)
    {
        const string entrySql = """
            SELECT IdTipoEntrada AS Id,
                   ISNULL(Nombre, N'') AS Name
            FROM dbo.T_TipoEntrada
            WHERE Nombre NOT IN (N'Armado de paquete', N'Anulación de armado')
            ORDER BY Nombre, IdTipoEntrada;
            """;

        const string exitSql = """
            SELECT IdTipoSalida AS Id,
                   ISNULL(Nombre, N'') AS Name
            FROM dbo.T_TipoSalida
            WHERE Nombre NOT IN (N'Venta', N'Armado de paquete', N'Anulación de armado')
            ORDER BY Nombre, IdTipoSalida;
            """;

        var rows = await session.Connection.QueryAsync<InventoryMovementTypeOption>(
            session.Command(
                tipo == StockMovementType.Entrada ? entrySql : exitSql,
                null,
                cancellationToken));
        return rows.ToList();
    }

    public async Task CreateReceiptAsync(
        StockReceiptHeader header,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            INSERT INTO dbo.T_EntradasInventario
                (TenantId, IdTienda, IdTipoEntrada, IdProveedor, OrdenCompra, NumFactura, Comentario,
                 CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, @IdTipoEntrada, @IdProveedor, @OrdenCompra, @NumFactura, @Comentario,
                 @Now, @IdUserAction);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var now = await clock.NowAsync(cancellationToken);
        var headerParameters = new
        {
            header.IdTienda,
            header.IdTipoEntrada,
            header.IdProveedor,
            header.OrdenCompra,
            header.NumFactura,
            header.Comentario,
            Now = now,
            header.IdUserAction
        };

        var idEntrada = await session.Connection.QuerySingleAsync<int>(
            session.Command(headerSql, headerParameters, cancellationToken));

        const string detailSql = """
            INSERT INTO dbo.T_DetalleEntradasInventario
                (TenantId, IdTienda, IdEntradasInventario, IdProducto, CodigoLote, FechaVencimiento,
                 Cantidad, CantidadBase, IdPresentacion, NombrePresentacion, FactorPresentacion,
                 CantidadPresentacion, CostoUnitario, Descuento, Impuesto, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, @IdEntrada, @IdProducto, @Lot, @Expiration,
                 @Quantity, @CantidadBase, @IdPresentacion, @PresentationName, @FactorPresentacion,
                 @CantidadPresentacion, @Cost, @Discount, @Tax, @Now, @IdUserAction);
            """;

        const string stockSql = """
            MERGE dbo.T_StockActual AS target
            USING (SELECT @TenantId AS TenantId,
                          @IdTienda AS IdTienda,
                          @IdProducto AS IdProducto,
                          @Lot AS CodigoLote,
                          @Expiration AS FechaVencimiento,
                          @Quantity AS Cantidad,
                          @Cost AS CostoUnitario) AS source
                ON target.TenantId = source.TenantId
               AND target.IdTienda = source.IdTienda
               AND target.IdProducto = source.IdProducto
               AND target.CodigoLote = source.CodigoLote
               AND target.FechaVencimiento = source.FechaVencimiento
            WHEN MATCHED THEN
                UPDATE SET
                    Cantidad = target.Cantidad + source.Cantidad,
                    CostoUnitario = CASE
                        WHEN target.Cantidad + source.Cantidad = 0 THEN source.CostoUnitario
                        ELSE (target.CostoUnitario * target.Cantidad + source.CostoUnitario * source.Cantidad)
                             / (target.Cantidad + source.Cantidad)
                    END
            WHEN NOT MATCHED THEN
                INSERT (TenantId, IdTienda, IdProducto, CodigoLote, FechaVencimiento, Cantidad, CostoUnitario)
                VALUES (source.TenantId, source.IdTienda, source.IdProducto, source.CodigoLote,
                        source.FechaVencimiento, source.Cantidad, source.CostoUnitario);
            """;

        foreach (var line in header.Lines)
        {
            var baseQuantity = line.CantidadBase > 0 ? line.CantidadBase : line.Quantity;
            var presentationQuantity = line.CantidadPresentacion > 0
                ? line.CantidadPresentacion
                : baseQuantity;
            var factor = line.FactorPresentacion > 0 ? line.FactorPresentacion : 1m;
            var detailParameters = new
            {
                header.IdTienda,
                IdEntrada = idEntrada,
                line.IdProducto,
                line.Lot,
                line.Expiration,
                line.Quantity,
                CantidadBase = baseQuantity,
                line.IdPresentacion,
                line.PresentationName,
                FactorPresentacion = factor,
                CantidadPresentacion = presentationQuantity,
                line.Cost,
                line.Discount,
                line.Tax,
                header.IdUserAction,
                Now = now
            };

            await session.Connection.ExecuteAsync(
                session.Command(detailSql, detailParameters, cancellationToken));
            await session.Connection.ExecuteAsync(
                session.Command(stockSql, detailParameters, cancellationToken));
        }
    }

    public Task CreateOutputAsync(
        StockOutputHeader header,
        CancellationToken cancellationToken)
        => CreateOutputAsync(header, allowNegativeStock: false, cancellationToken);

    public async Task CreateOutputAsync(
        StockOutputHeader header,
        bool allowNegativeStock,
        CancellationToken cancellationToken)
    {
        var idTipoSalida = header.IdTipoSalida
            ?? await GetExitTypeIdAsync("Ajuste negativo", cancellationToken);

        const string headerSql = """
            INSERT INTO dbo.T_SalidasInventario
                (TenantId, IdTipoSalida, IdProveedor, OrdenCompra, NumFactura, Comentario,
                 CreationDate, UpdateDate, IdUserAction, IdTienda)
            VALUES
                (@TenantId, @IdTipoSalida, @IdProveedor, @OrdenCompra, @NumFactura, @Comentario,
                 @Now, @Now, @IdUserAction, @IdTienda);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var now = await clock.NowAsync(cancellationToken);
        var idSalida = await session.Connection.QuerySingleAsync<int>(
            session.Command(headerSql, new
            {
                header.Comentario,
                header.IdUserAction,
                header.IdTienda,
                IdTipoSalida = idTipoSalida,
                header.IdProveedor,
                header.NumFactura,
                header.OrdenCompra,
                Now = now
            }, cancellationToken));

        const string detailSql = """
            INSERT INTO dbo.T_DetalleSalidasInventario
                (TenantId, IdSalidasInventario, IdProducto, CodigoLote, FechaVencimiento,
                 Cantidad, CantidadBase, IdPresentacion, NombrePresentacion, FactorPresentacion,
                 CantidadPresentacion, CostoUnitario, CreationDate, UpdateDate, IdUserAction, IdTienda)
            VALUES
                (@TenantId, @IdSalida, @IdProducto, @Lot, @Expiration,
                 @Quantity, @CantidadBase, @IdPresentacion, @PresentationName, @FactorPresentacion,
                 @CantidadPresentacion, @Cost, @Now, @Now, @IdUserAction, @IdTienda);
            """;

        var stockSql = allowNegativeStock
            ? """
              UPDATE dbo.T_StockActual
              SET Cantidad = Cantidad - @Quantity
              WHERE TenantId = @TenantId
                AND IdTienda = @IdTienda
                AND IdProducto = @IdProducto
                AND CodigoLote = @Lot
                AND FechaVencimiento = @Expiration;
              """
            : """
              UPDATE dbo.T_StockActual
              SET Cantidad = Cantidad - @Quantity
              WHERE TenantId = @TenantId
                AND IdTienda = @IdTienda
                AND IdProducto = @IdProducto
                AND CodigoLote = @Lot
                AND FechaVencimiento = @Expiration
                AND Cantidad >= @Quantity;
              """;

        const string insertNegativeSql = """
            INSERT INTO dbo.T_StockActual
                (TenantId, IdTienda, IdProducto, CodigoLote, FechaVencimiento, Cantidad, CostoUnitario)
            VALUES
                (@TenantId, @IdTienda, @IdProducto, @Lot, @Expiration, -@Quantity, @Cost);
            """;

        foreach (var allocation in header.Allocations)
        {
            var factor = header.FactorPresentacion > 0 ? header.FactorPresentacion : 1m;
            var presentationQuantity = decimal.Round(
                allocation.Quantity / factor,
                4,
                MidpointRounding.AwayFromZero);
            var parameters = new
            {
                header.IdTienda,
                IdSalida = idSalida,
                header.IdProducto,
                allocation.Lot,
                allocation.Expiration,
                allocation.Quantity,
                CantidadBase = allocation.Quantity,
                header.IdPresentacion,
                header.PresentationName,
                FactorPresentacion = factor,
                CantidadPresentacion = presentationQuantity,
                allocation.Cost,
                header.IdUserAction,
                Now = now
            };

            await session.Connection.ExecuteAsync(
                session.Command(detailSql, parameters, cancellationToken));
            var affected = await session.Connection.ExecuteAsync(
                session.Command(stockSql, parameters, cancellationToken));
            if (affected == 0 && allowNegativeStock)
            {
                affected = await session.Connection.ExecuteAsync(
                    session.Command(insertNegativeSql, parameters, cancellationToken));
            }

            if (affected != 1)
            {
                throw new InvalidOperationException($"No hay stock suficiente para el lote {allocation.Lot}.");
            }
        }
    }

    public async Task CreateSaleOutputAsync(
        SaleOutputHeader header,
        CancellationToken cancellationToken)
    {
        const string typeSql = """
            SELECT TOP (1) IdTipoSalida
            FROM dbo.T_TipoSalida
            WHERE Nombre = @name
            """;

        var idTipoSalida = await session.Connection.QuerySingleOrDefaultAsync<int?>(
            session.Command(typeSql, new { name = "Venta" }, cancellationToken));
        if (idTipoSalida is null)
        {
            throw new InvalidOperationException("No existe el tipo de salida Venta.");
        }

        const string headerSql = """
            INSERT INTO dbo.T_SalidasInventario
                (TenantId, IdTienda, IdTipoSalida, IdProveedor, OrdenCompra, NumFactura, Comentario,
                 CreationDate, UpdateDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, @idTipoSalida, NULL, NULL, @NumeroVenta, @Comentario,
                 @CreationDate, @CreationDate, @IdUserAction);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var idSalida = await session.Connection.QuerySingleAsync<int>(
            session.Command(headerSql, new
            {
                header.IdTienda,
                idTipoSalida,
                header.NumeroVenta,
                Comentario = $"Venta {header.NumeroVenta}",
                header.CreationDate,
                header.IdUserAction
            }, cancellationToken));

        const string detailSql = """
            INSERT INTO dbo.T_DetalleSalidasInventario
                (TenantId, IdTienda, IdSalidasInventario, IdProducto, CodigoLote, FechaVencimiento,
                 Cantidad, CantidadBase, IdPresentacion, NombrePresentacion, FactorPresentacion,
                 CantidadPresentacion, CostoUnitario, CreationDate, UpdateDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, @IdSalida, @IdProducto, @Lot, @Expiration,
                 @Quantity, @CantidadBase, @IdPresentacion, @PresentationName, @FactorPresentacion,
                 @CantidadPresentacion, @Cost, @CreationDate, @CreationDate, @IdUserAction);
            """;

        foreach (var line in header.Lines)
        {
            var presentationQuantity = line.CantidadPresentacion > 0
                ? line.CantidadPresentacion
                : line.Allocation.Quantity;
            var factor = line.FactorPresentacion > 0 ? line.FactorPresentacion : 1m;

            await session.Connection.ExecuteAsync(
                session.Command(detailSql, new
                {
                    header.IdTienda,
                    IdSalida = idSalida,
                    line.IdProducto,
                    line.Allocation.Lot,
                    line.Allocation.Expiration,
                    Quantity = line.Allocation.Quantity,
                    CantidadBase = line.Allocation.Quantity,
                    line.IdPresentacion,
                    PresentationName = line.PresentationName,
                    FactorPresentacion = factor,
                    CantidadPresentacion = presentationQuantity,
                    line.Allocation.Cost,
                    header.CreationDate,
                    header.IdUserAction
                }, cancellationToken));
        }
    }

    public async Task<IReadOnlyList<InventoryMovementListItem>> GetMovementsAsync(
        int idTienda,
        int? idUser,
        StockMovementType? tipo,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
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
                CantidadBase
            FROM (
                SELECT
                    N'Entrada' AS Tipo,
                    e.IdEntradasInventario AS IdMovimiento,
                    e.CreationDate,
                    d.IdProducto,
                    ISNULL(p.Nombre, N'') AS Producto,
                    ISNULL(p.CodigoBarras, N'') AS Barcode,
                    d.CodigoLote,
                    d.FechaVencimiento,
                    d.Cantidad,
                    d.CostoUnitario,
                    ISNULL(d.NombrePresentacion, N'') AS PresentationName,
                    ISNULL(d.FactorPresentacion, 1) AS FactorPresentacion,
                    ISNULL(d.CantidadPresentacion, d.Cantidad) AS CantidadPresentacion,
                    ISNULL(d.CantidadBase, d.Cantidad) AS CantidadBase,
                    te.Nombre AS TipoDocumento,
                    e.NumFactura,
                    e.Comentario,
                    ISNULL(u.UserName, N'') AS Usuario,
                    ISNULL(pr.NombreRazonSocial, N'') AS Proveedor,
                    e.IdUserAction
                FROM dbo.T_DetalleEntradasInventario d
                INNER JOIN dbo.T_EntradasInventario e
                    ON e.TenantId = d.TenantId
                   AND e.IdEntradasInventario = d.IdEntradasInventario
                INNER JOIN dbo.T_Productos p
                    ON p.TenantId = d.TenantId
                   AND p.IdProducto = d.IdProducto
                   AND p.Activo = 1
                LEFT JOIN dbo.T_TipoEntrada te
                    ON te.IdTipoEntrada = e.IdTipoEntrada
                LEFT JOIN dbo.T_User u
                    ON u.TenantId = e.TenantId
                   AND u.IdUser = e.IdUserAction
                LEFT JOIN dbo.T_Proveedores pr
                    ON pr.IdProveedor = e.IdProveedor
                   AND pr.TenantId = e.TenantId
                WHERE e.TenantId = @TenantId
                  AND e.IdTienda = @idTienda

                UNION ALL

                SELECT
                    N'Salida' AS Tipo,
                    s.IdSalidasInventario AS IdMovimiento,
                    s.CreationDate,
                    d.IdProducto,
                    ISNULL(p.Nombre, N'') AS Producto,
                    ISNULL(p.CodigoBarras, N'') AS Barcode,
                    d.CodigoLote,
                    d.FechaVencimiento,
                    d.Cantidad,
                    d.CostoUnitario,
                    ISNULL(d.NombrePresentacion, N'') AS PresentationName,
                    ISNULL(d.FactorPresentacion, 1) AS FactorPresentacion,
                    ISNULL(d.CantidadPresentacion, d.Cantidad) AS CantidadPresentacion,
                    ISNULL(d.CantidadBase, d.Cantidad) AS CantidadBase,
                    ts.Nombre AS TipoDocumento,
                    s.NumFactura,
                    s.Comentario,
                    ISNULL(u.UserName, N'') AS Usuario,
                    ISNULL(pr.NombreRazonSocial, N'') AS Proveedor,
                    s.IdUserAction
                FROM dbo.T_DetalleSalidasInventario d
                INNER JOIN dbo.T_SalidasInventario s
                    ON s.TenantId = d.TenantId
                   AND s.IdSalidasInventario = d.IdSalidasInventario
                INNER JOIN dbo.T_Productos p
                    ON p.TenantId = d.TenantId
                   AND p.IdProducto = d.IdProducto
                   AND p.Activo = 1
                LEFT JOIN dbo.T_TipoSalida ts
                    ON ts.IdTipoSalida = s.IdTipoSalida
                LEFT JOIN dbo.T_User u
                    ON u.TenantId = s.TenantId
                   AND u.IdUser = s.IdUserAction
                LEFT JOIN dbo.T_Proveedores pr
                    ON pr.IdProveedor = s.IdProveedor
                   AND pr.TenantId = s.TenantId
                WHERE s.TenantId = @TenantId
                  AND s.IdTienda = @idTienda
            ) x
            WHERE (@tipo IS NULL OR x.Tipo = @tipo)
              AND (@idUser IS NULL OR x.IdUserAction = @idUser)
              AND (@from IS NULL OR x.CreationDate >= @from)
              AND (@to IS NULL OR x.CreationDate < DATEADD(day, 1, @to))
              AND (@term IS NULL
                   OR @term = N''
                    OR x.Producto LIKE N'%' + @term + N'%'
                    OR x.Barcode LIKE N'%' + @term + N'%'
                    OR EXISTS (
                        SELECT 1
                        FROM dbo.T_ProductoPresentaciones ppb
                        WHERE ppb.TenantId = @TenantId
                          AND ppb.IdProducto = x.IdProducto
                          AND ppb.Activo = 1
                          AND ppb.CodigoBarras LIKE N'%' + @term + N'%')
                    OR x.CodigoLote LIKE N'%' + @term + N'%'
                    OR x.NumFactura LIKE N'%' + @term + N'%'
                    OR x.IdProducto = TRY_CONVERT(int, LTRIM(RTRIM(@term))))
            ORDER BY x.CreationDate DESC, x.IdMovimiento DESC
            """;

        var tipoName = tipo?.ToString();
        var rows = await session.Connection.QueryAsync<InventoryMovementRow>(
            session.Command(sql, new { idTienda, idUser, tipo = tipoName, term, from, to, take }, cancellationToken));
        return rows
            .Select(row => new InventoryMovementListItem(
                Enum.Parse<StockMovementType>(row.Tipo, ignoreCase: true),
                row.IdMovimiento,
                row.CreationDate,
                row.IdProducto,
                row.Producto,
                row.CodigoLote,
                row.FechaVencimiento is null
                    ? null
                    : DateOnly.FromDateTime(row.FechaVencimiento.Value),
                row.Cantidad,
                row.CostoUnitario,
                row.TipoDocumento,
                row.NumFactura,
                row.Comentario,
                row.Usuario,
                row.Proveedor,
                row.PresentationName,
                row.FactorPresentacion,
                row.CantidadPresentacion,
                row.CantidadBase,
                row.Barcode))
            .ToList();
    }

    private sealed record InventoryMovementRow(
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
        string Proveedor,
        string PresentationName,
        decimal FactorPresentacion,
        decimal CantidadPresentacion,
        decimal CantidadBase);

    private sealed record StockLotRow(
        string Lot,
        DateTime Expiration,
        decimal Available,
        decimal Cost);

    private sealed record StockByProductRow(int IdProducto, decimal Stock);
}
