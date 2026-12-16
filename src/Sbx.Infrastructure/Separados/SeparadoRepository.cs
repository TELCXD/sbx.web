using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Sales;
using Sbx.Application.Separados;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Separados;

public sealed class SeparadoRepository(IDbSession session) : ISeparadoRepository
{
    public async Task<SeparadoCreated> CreateAsync(
        int idTienda,
        int idCliente,
        int idVendedor,
        int idMetodoPago,
        DateOnly? fechaVencimiento,
        decimal total,
        int userId,
        DateTime now,
        IReadOnlyList<SuspendedSaleLineInput> lines,
        IReadOnlyList<SeparadoStockReservation> reservations,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            INSERT INTO dbo.T_Separados
                (TenantId, IdTienda, Numero, IdCliente, IdVendedor, IdMetodoPago, Estado,
                 Total, Abonado, Saldo, FechaVencimiento, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, N'', @IdCliente, @IdVendedor, @IdMetodoPago, N'ABIERTO',
                 @Total, 0, @Total, @FechaVencimiento, @Now, @IdUserAction);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var id = await session.Connection.QuerySingleAsync<int>(
            session.Command(headerSql, new
            {
                idTienda,
                IdCliente = idCliente,
                IdVendedor = idVendedor,
                idMetodoPago,
                Total = total,
                fechaVencimiento,
                Now = now,
                IdUserAction = userId
            }, cancellationToken));

        const string numberSql = """
            UPDATE dbo.T_Separados
            SET Numero = CONCAT(N'SEP-', RIGHT(CONCAT(N'000000', CAST(@Id AS NVARCHAR(20))), 6))
            WHERE TenantId = @TenantId
              AND IdSeparado = @Id;
            SELECT Numero
            FROM dbo.T_Separados
            WHERE TenantId = @TenantId
              AND IdSeparado = @Id;
            """;
        var numero = await session.Connection.QuerySingleAsync<string>(
            session.Command(numberSql, new { Id = id }, cancellationToken));

        const string detailSql = """
            INSERT INTO dbo.T_SeparadoDetalle
                (TenantId, IdTienda, IdSeparado, IdProducto, Sku, CodigoBarras, NombreProducto,
                 Cantidad, CantidadBase, IdPresentacion, NombrePresentacion, FactorPresentacion,
                 UnidadMedida, PrecioUnitario, CostoUnitario, Descuento, Impuesto, NombreTributo,
                 CodigoLote, FechaVencimiento, IdPromocion, NombrePromocion, TipoPromocion,
                 ValorPromocion, FinPromocion)
            VALUES
                (@TenantId, @IdTienda, @IdSeparado, @IdProducto, @Sku, @CodigoBarras, @NombreProducto,
                 @Cantidad, @CantidadBase, @IdPresentacion, @NombrePresentacion, @FactorPresentacion,
                 @UnidadMedida, @PrecioUnitario, @CostoUnitario, @Descuento, @Impuesto, @NombreTributo,
                 @CodigoLote, @FechaVencimiento, @IdPromocion, @NombrePromocion, @TipoPromocion,
                 @ValorPromocion, @FinPromocion);
            """;

        foreach (var line in lines)
        {
            await session.Connection.ExecuteAsync(
                session.Command(detailSql, new
                {
                    idTienda,
                    IdSeparado = id,
                    line.IdProducto,
                    line.Sku,
                    CodigoBarras = line.Barcode,
                    NombreProducto = line.ProductName,
                    Cantidad = line.Quantity,
                    CantidadBase = line.BaseQuantity > 0m ? line.BaseQuantity : line.Quantity,
                    line.IdPresentacion,
                    NombrePresentacion = line.UnitOfMeasure,
                    FactorPresentacion = line.FactorBase > 0m ? line.FactorBase : 1m,
                    UnidadMedida = line.UnitOfMeasure,
                    PrecioUnitario = line.UnitPrice,
                    CostoUnitario = line.Cost,
                    Descuento = line.DiscountAmount,
                    Impuesto = line.TaxAmount,
                    NombreTributo = line.TaxName,
                    CodigoLote = line.Lot,
                    FechaVencimiento = line.Expiration,
                    IdPromocion = line.IdPromocion,
                    NombrePromocion = line.NombrePromocion,
                    TipoPromocion = line.TipoPromocion,
                    ValorPromocion = line.ValorPromocion,
                    FinPromocion = line.FinPromocion
                }, cancellationToken));
        }

        const string stockSql = """
            INSERT INTO dbo.T_SeparadoStock
                (TenantId, IdTienda, IdSeparado, IdProducto, CodigoLote, FechaVencimiento,
                 CantidadBase, CostoUnitario, IdPresentacion, NombrePresentacion,
                 FactorPresentacion, CantidadPresentacion)
            VALUES
                (@TenantId, @IdTienda, @IdSeparado, @IdProducto, @CodigoLote, @FechaVencimiento,
                 @CantidadBase, @CostoUnitario, @IdPresentacion, @NombrePresentacion,
                 @FactorPresentacion, @CantidadPresentacion);
            """;
        foreach (var reservation in reservations)
        {
            await session.Connection.ExecuteAsync(
                session.Command(stockSql, new
                {
                    idTienda,
                    IdSeparado = id,
                    reservation.IdProducto,
                    reservation.CodigoLote,
                    reservation.FechaVencimiento,
                    reservation.CantidadBase,
                    reservation.CostoUnitario,
                    reservation.IdPresentacion,
                    reservation.NombrePresentacion,
                    reservation.FactorPresentacion,
                    reservation.CantidadPresentacion
                }, cancellationToken));
        }

        return new SeparadoCreated(id, numero);
    }

    public async Task<IReadOnlyList<SeparadoListItem>> ListAsync(
        int idTienda,
        string? term,
        string? estado,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                s.IdSeparado AS Id,
                s.Numero,
                s.CreationDate AS CreatedAt,
                COALESCE(NULLIF(LTRIM(RTRIM(cl.NombreRazonSocial)), N''), cl.NumeroDocumento, N'-') AS ClientName,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(COALESCE(vd.Nombre, N'') + N' ' + COALESCE(vd.Apellido, N''))), N''),
                    vd.NumeroDocumento,
                    N'-') AS SellerName,
                s.Total,
                s.Abonado,
                s.Saldo,
                s.Estado,
                s.FechaVencimiento,
                s.IdVenta,
                CASE WHEN v.IdVenta IS NULL THEN NULL
                     ELSE CONCAT(ISNULL(v.Prefijo, N''), CAST(ISNULL(v.Consecutivo, 0) AS NVARCHAR(30)))
                END AS SaleNumber
            FROM dbo.T_Separados s
            LEFT JOIN dbo.T_Cliente cl
              ON cl.IdCliente = s.IdCliente
             AND cl.TenantId = s.TenantId
            LEFT JOIN dbo.T_Vendedor vd
              ON vd.IdVendedor = s.IdVendedor
             AND vd.TenantId = s.TenantId
            LEFT JOIN dbo.T_Ventas v
              ON v.IdVenta = s.IdVenta
             AND v.TenantId = s.TenantId
            WHERE s.TenantId = @TenantId
              AND s.IdTienda = @idTienda
              AND (@estado IS NULL OR s.Estado = @estado)
              AND (@from IS NULL OR s.CreationDate >= @from)
              AND (@to IS NULL OR s.CreationDate < DATEADD(DAY, 1, @to))
              AND (@term IS NULL
                   OR s.Numero LIKE N'%' + @term + N'%'
                   OR cl.NombreRazonSocial LIKE N'%' + @term + N'%'
                   OR cl.NumeroDocumento LIKE N'%' + @term + N'%')
            ORDER BY s.CreationDate DESC, s.IdSeparado DESC
            """;

        var rows = await session.Connection.QueryAsync<SeparadoListItemRow>(
            session.Command(sql, new { idTienda, term, estado, from, to, take }, cancellationToken));
        return rows
            .Select(row => new SeparadoListItem(
                row.Id,
                row.Numero,
                row.CreatedAt,
                row.ClientName,
                row.SellerName,
                row.Total,
                row.Abonado,
                row.Saldo,
                row.Estado,
                row.FechaVencimiento is null ? null : DateOnly.FromDateTime(row.FechaVencimiento.Value),
                row.IdVenta,
                row.SaleNumber))
            .ToList();
    }

    public async Task<SeparadoDto?> GetByIdAsync(
        int idTienda,
        int idSeparado,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            SELECT
                s.IdSeparado AS Id,
                s.Numero,
                s.IdTienda,
                s.IdCliente,
                COALESCE(NULLIF(LTRIM(RTRIM(cl.NombreRazonSocial)), N''), cl.NumeroDocumento, N'-') AS ClientName,
                s.IdVendedor,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(COALESCE(vd.Nombre, N'') + N' ' + COALESCE(vd.Apellido, N''))), N''),
                    vd.NumeroDocumento,
                    N'-') AS SellerName,
                s.Estado,
                s.Total,
                s.Abonado,
                s.Saldo,
                s.CreationDate AS CreatedAt,
                s.FechaVencimiento,
                s.IdVenta,
                CASE WHEN v.IdVenta IS NULL THEN NULL
                     ELSE CONCAT(ISNULL(v.Prefijo, N''), CAST(ISNULL(v.Consecutivo, 0) AS NVARCHAR(30)))
                END AS SaleNumber,
                COALESCE(NULLIF(LTRIM(RTRIM(u.UserName)), N''), N'-') AS UserName
            FROM dbo.T_Separados s
            LEFT JOIN dbo.T_Cliente cl
              ON cl.IdCliente = s.IdCliente
             AND cl.TenantId = s.TenantId
            LEFT JOIN dbo.T_Vendedor vd
              ON vd.IdVendedor = s.IdVendedor
             AND vd.TenantId = s.TenantId
            LEFT JOIN dbo.T_Ventas v
              ON v.IdVenta = s.IdVenta
             AND v.TenantId = s.TenantId
            LEFT JOIN dbo.T_User u
              ON u.IdUser = s.IdUserAction
             AND u.TenantId = s.TenantId
            WHERE s.TenantId = @TenantId
              AND s.IdTienda = @idTienda
              AND s.IdSeparado = @idSeparado;
            """;
        var header = await session.Connection.QuerySingleOrDefaultAsync<SeparadoHeaderRow>(
            session.Command(headerSql, new { idTienda, idSeparado }, cancellationToken));
        if (header is null)
        {
            return null;
        }

        const string linesSql = """
            SELECT
                d.IdProducto,
                d.Sku,
                d.CodigoBarras AS Barcode,
                d.NombreProducto AS ProductName,
                d.Cantidad AS Quantity,
                d.UnidadMedida AS UnitOfMeasure,
                d.PrecioUnitario AS UnitPrice,
                d.CostoUnitario AS Cost,
                d.Descuento AS DiscountAmount,
                d.Impuesto AS TaxAmount,
                COALESCE(d.NombreTributo, N'No aplica') AS TaxName,
                d.IdPresentacion,
                d.FactorPresentacion AS FactorBase,
                d.CantidadBase AS BaseQuantity,
                d.CodigoLote AS Lot,
                d.FechaVencimiento AS Expiration,
                d.IdPromocion,
                d.NombrePromocion,
                d.TipoPromocion,
                d.ValorPromocion,
                d.FinPromocion
            FROM dbo.T_SeparadoDetalle d
            WHERE d.TenantId = @TenantId
              AND d.IdSeparado = @idSeparado
            ORDER BY d.IdSeparadoDetalle;
            """;
        var lineRows = await session.Connection.QueryAsync<SeparadoLineRow>(
            session.Command(linesSql, new { idSeparado }, cancellationToken));
        var lines = lineRows
            .Select(row => new SeparadoLineDto(
                row.IdProducto,
                row.Sku,
                row.Barcode,
                row.ProductName,
                row.Quantity,
                row.UnitOfMeasure,
                row.UnitPrice,
                row.Cost,
                row.DiscountAmount,
                row.TaxAmount,
                row.TaxName,
                row.IdPresentacion,
                row.FactorBase,
                row.BaseQuantity,
                row.Lot,
                row.Expiration is null ? null : DateOnly.FromDateTime(row.Expiration.Value),
                row.IdPromocion,
                row.NombrePromocion,
                row.TipoPromocion,
                row.ValorPromocion,
                row.FinPromocion is null ? null : DateOnly.FromDateTime(row.FinPromocion.Value)))
            .ToList();

        const string abonosSql = """
            SELECT
                a.IdAbono,
                a.IdMetodoPago,
                COALESCE(mp.Codigo, N'') AS MethodCode,
                COALESCE(mp.Nombre, N'-') AS MethodName,
                ISNULL(a.IdBanco, 1) AS IdBanco,
                COALESCE(b.Nombre, N'-') AS BankName,
                a.Monto AS Amount,
                a.Recibido AS Received,
                a.Cambio AS Change,
                a.Referencia AS Reference,
                a.CreationDate AS CreatedAt,
                COALESCE(NULLIF(LTRIM(RTRIM(u.UserName)), N''), N'-') AS UserName
            FROM dbo.T_SeparadoAbonos a
            LEFT JOIN dbo.T_MetodoPago mp
              ON mp.IdMetodoPago = a.IdMetodoPago
            LEFT JOIN dbo.T_Bancos b
              ON b.IdBanco = a.IdBanco
            LEFT JOIN dbo.T_User u
              ON u.IdUser = a.IdUserAction
             AND u.TenantId = a.TenantId
            WHERE a.TenantId = @TenantId
              AND a.IdSeparado = @idSeparado
            ORDER BY a.IdAbono;
            """;
        var abonos = (await session.Connection.QueryAsync<SeparadoAbonoDto>(
            session.Command(abonosSql, new { idSeparado }, cancellationToken))).ToList();

        return new SeparadoDto(
            header.Id,
            header.Numero,
            header.IdTienda,
            header.IdCliente,
            header.ClientName,
            header.IdVendedor,
            header.SellerName,
            header.Estado,
            header.Total,
            header.Abonado,
            header.Saldo,
            header.CreatedAt,
            header.FechaVencimiento is null ? null : DateOnly.FromDateTime(header.FechaVencimiento.Value),
            header.IdVenta,
            header.SaleNumber,
            header.UserName,
            lines,
            abonos);
    }

    public async Task<IReadOnlyList<SeparadoStockReservation>> GetReservationsAsync(
        int idTienda,
        int idSeparado,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                IdProducto,
                CodigoLote,
                FechaVencimiento,
                CantidadBase,
                CostoUnitario,
                IdPresentacion,
                NombrePresentacion,
                FactorPresentacion,
                CantidadPresentacion
            FROM dbo.T_SeparadoStock
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdSeparado = @idSeparado
            ORDER BY IdSeparadoStock;
            """;
        var rows = await session.Connection.QueryAsync<SeparadoStockReservationRow>(
            session.Command(sql, new { idTienda, idSeparado }, cancellationToken));
        return rows
            .Select(row => new SeparadoStockReservation(
                row.IdProducto,
                row.CodigoLote,
                DateOnly.FromDateTime(row.FechaVencimiento),
                row.CantidadBase,
                row.CostoUnitario,
                row.IdPresentacion,
                row.NombrePresentacion,
                row.FactorPresentacion,
                row.CantidadPresentacion))
            .ToList();
    }

    public async Task<int> AddAbonoAsync(
        int idTienda,
        int idSeparado,
        int idMetodoPago,
        int idBanco,
        decimal amount,
        decimal received,
        decimal change,
        string? reference,
        int? sessionId,
        int userId,
        DateTime now,
        bool updateTotals,
        CancellationToken cancellationToken)
    {
        const string insertSql = """
            INSERT INTO dbo.T_SeparadoAbonos
                (TenantId, IdTienda, IdSeparado, IdMetodoPago, IdBanco, Monto, Recibido, Cambio,
                 Referencia, IdAperturaCierreCaja, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @idTienda, @idSeparado, @idMetodoPago, @idBanco, @amount, @received, @change,
                 @reference, @sessionId, @now, @userId);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;
        var idAbono = await session.Connection.QuerySingleAsync<int>(
            session.Command(insertSql, new
            {
                idTienda,
                idSeparado,
                idMetodoPago,
                idBanco,
                amount,
                received,
                change,
                reference,
                sessionId,
                now,
                userId
            }, cancellationToken));

        if (updateTotals)
        {
            const string updateSql = """
                UPDATE dbo.T_Separados
                SET Abonado = Abonado + @amount,
                    Saldo = Saldo - @amount,
                    IdMetodoPago = @idMetodoPago,
                    UpdateDate = @now
                WHERE TenantId = @TenantId
                  AND IdTienda = @idTienda
                  AND IdSeparado = @idSeparado
                  AND Estado = N'ABIERTO';
                """;
            var affected = await session.Connection.ExecuteAsync(
                session.Command(updateSql, new { idTienda, idSeparado, idMetodoPago, amount, now }, cancellationToken));
            if (affected != 1)
            {
                throw new InvalidOperationException("No se pudo actualizar el saldo del separado.");
            }
        }

        return idAbono;
    }

    public async Task MarkInvoicedAsync(
        int idTienda,
        int idSeparado,
        int idVenta,
        int userId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Separados
            SET Estado = N'FACTURADO',
                IdVenta = @idVenta,
                UpdateDate = @now,
                EstadoAt = @now,
                EstadoBy = @userId
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdSeparado = @idSeparado
              AND Estado = N'ABIERTO';
            """;
        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new { idTienda, idSeparado, idVenta, userId, now }, cancellationToken));
        if (affected != 1)
        {
            throw new InvalidOperationException("No se pudo facturar el separado.");
        }
    }

    public async Task MarkCancelledAsync(
        int idTienda,
        int idSeparado,
        int userId,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Separados
            SET Estado = N'CANCELADO',
                Abonado = 0,
                Saldo = 0,
                UpdateDate = @now,
                EstadoAt = @now,
                EstadoBy = @userId
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdSeparado = @idSeparado
              AND Estado = N'ABIERTO';
            """;
        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new { idTienda, idSeparado, userId, now }, cancellationToken));
        if (affected != 1)
        {
            throw new InvalidOperationException("No se pudo cancelar el separado.");
        }
    }

    private sealed class SeparadoListItemRow
    {
        public int Id { get; init; }
        public string Numero { get; init; } = string.Empty;
        public DateTime CreatedAt { get; init; }
        public string ClientName { get; init; } = string.Empty;
        public string SellerName { get; init; } = string.Empty;
        public decimal Total { get; init; }
        public decimal Abonado { get; init; }
        public decimal Saldo { get; init; }
        public string Estado { get; init; } = string.Empty;
        public DateTime? FechaVencimiento { get; init; }
        public int? IdVenta { get; init; }
        public string? SaleNumber { get; init; }
    }

    private sealed class SeparadoLineRow
    {
        public int IdProducto { get; init; }
        public string? Sku { get; init; }
        public string? Barcode { get; init; }
        public string ProductName { get; init; } = string.Empty;
        public decimal Quantity { get; init; }
        public string? UnitOfMeasure { get; init; }
        public decimal UnitPrice { get; init; }
        public decimal Cost { get; init; }
        public decimal DiscountAmount { get; init; }
        public decimal TaxAmount { get; init; }
        public string TaxName { get; init; } = "No aplica";
        public int? IdPresentacion { get; init; }
        public decimal FactorBase { get; init; }
        public decimal BaseQuantity { get; init; }
        public string? Lot { get; init; }
        public DateTime? Expiration { get; init; }
        public int? IdPromocion { get; init; }
        public string? NombrePromocion { get; init; }
        public string? TipoPromocion { get; init; }
        public decimal? ValorPromocion { get; init; }
        public DateTime? FinPromocion { get; init; }
    }

    private sealed class SeparadoStockReservationRow
    {
        public int IdProducto { get; init; }
        public string CodigoLote { get; init; } = string.Empty;
        public DateTime FechaVencimiento { get; init; }
        public decimal CantidadBase { get; init; }
        public decimal CostoUnitario { get; init; }
        public int? IdPresentacion { get; init; }
        public string? NombrePresentacion { get; init; }
        public decimal FactorPresentacion { get; init; }
        public decimal CantidadPresentacion { get; init; }
    }

    private sealed class SeparadoHeaderRow
    {
        public int Id { get; init; }
        public string Numero { get; init; } = string.Empty;
        public int IdTienda { get; init; }
        public int? IdCliente { get; init; }
        public string ClientName { get; init; } = string.Empty;
        public int? IdVendedor { get; init; }
        public string SellerName { get; init; } = string.Empty;
        public string Estado { get; init; } = string.Empty;
        public decimal Total { get; init; }
        public decimal Abonado { get; init; }
        public decimal Saldo { get; init; }
        public DateTime CreatedAt { get; init; }
        public DateTime? FechaVencimiento { get; init; }
        public int? IdVenta { get; init; }
        public string? SaleNumber { get; init; }
        public string UserName { get; init; } = string.Empty;
    }
}
