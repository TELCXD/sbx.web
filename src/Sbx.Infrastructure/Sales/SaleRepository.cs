using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Sales;
using Sbx.Domain.Inventory;
using Sbx.Domain.Sales;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Sales;

public sealed class SaleRepository(IDbSession session) : ISaleRepository
{
    public async Task<IReadOnlyList<SellerListItem>> GetSellersAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT v.IdVendedor,
                   COALESCE(
                       NULLIF(LTRIM(RTRIM(COALESCE(v.Nombre, N'') + N' ' + COALESCE(v.Apellido, N''))), N''),
                       v.NumeroDocumento,
                       N'Vendedor ' + CAST(v.IdVendedor AS NVARCHAR(10))) AS Name
            FROM dbo.T_Vendedor v
            WHERE v.TenantId = @TenantId
              AND ISNULL(v.Estado, 1) = 1
            ORDER BY v.IdVendedor;
            """;

        var sellers = await session.Connection.QueryAsync<SellerListItem>(
            session.Command(sql, new { TenantId = tenantId }, cancellationToken));
        return sellers.ToList();
    }

    public Task<ClientListItem?> GetDefaultClientAsync(
        int tenantId,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (1)
                   c.IdCliente,
                   c.NumeroDocumento AS Document,
                   COALESCE(NULLIF(LTRIM(RTRIM(c.NombreRazonSocial)), N''), c.NumeroDocumento) AS Name
            FROM dbo.T_Cliente c
            WHERE c.TenantId = @TenantId
              AND c.Estado = 1
              AND c.NombreRazonSocial = N'Consumidor final'
            ORDER BY c.IdCliente;
            """;

        return session.Connection.QuerySingleOrDefaultAsync<ClientListItem?>(
            session.Command(sql, new { TenantId = tenantId }, cancellationToken));
    }

    public async Task<IReadOnlyList<ClientListItem>> SearchClientsAsync(
        int tenantId,
        string term,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                   c.IdCliente,
                   c.NumeroDocumento AS Document,
                   COALESCE(NULLIF(LTRIM(RTRIM(c.NombreRazonSocial)), N''), c.NumeroDocumento) AS Name
            FROM dbo.T_Cliente c
            WHERE c.TenantId = @TenantId
              AND c.Estado = 1
              AND (@term = N''
                   OR c.NumeroDocumento LIKE N'%' + @term + N'%'
                   OR c.NombreRazonSocial LIKE N'%' + @term + N'%'
                   OR c.Telefono LIKE N'%' + @term + N'%'
                   OR c.Email LIKE N'%' + @term + N'%')
            ORDER BY c.NombreRazonSocial, c.IdCliente;
            """;

        var clients = await session.Connection.QueryAsync<ClientListItem>(
            session.Command(sql, new { TenantId = tenantId, term, take }, cancellationToken));
        return clients.ToList();
    }

    public async Task<IReadOnlyList<PaymentMethodListItem>> GetPaymentMethodsAsync(
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT mp.IdMetodoPago,
                   mp.Codigo AS Code,
                   mp.Nombre AS Name,
                   CAST(ISNULL(mp.PermiteVuelto, 0) AS BIT) AS AllowsChange
            FROM dbo.T_MetodoPago mp
            LEFT JOIN dbo.T_MetodoPagoConfig config
                ON config.TenantId = @TenantId
               AND config.IdMetodoPago = mp.IdMetodoPago
            WHERE ISNULL(mp.Activo, 1) = 1
              AND ISNULL(config.Activo, 1) = 1
            ORDER BY mp.IdMetodoPago;
            """;

        var methods = await session.Connection.QueryAsync<PaymentMethodListItem>(
            session.Command(sql, null, cancellationToken));
        return methods.ToList();
    }

    public async Task<IReadOnlyList<BankListItem>> GetBanksAsync(CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT b.IdBanco,
                   b.Nombre AS Name
            FROM dbo.T_Bancos b
            WHERE ISNULL(b.Estado, 1) = 1
            ORDER BY CASE WHEN b.IdBanco = 1 THEN 0 ELSE 1 END, b.Nombre;
            """;

        var banks = await session.Connection.QueryAsync<BankListItem>(
            session.Command(sql, null, cancellationToken));
        return banks.ToList();
    }

    public async Task<int> CreateAsync(
        Sale sale,
        IReadOnlyList<(int IdProducto, StockAllocation Allocation)> decrements,
        int idUserAction,
        bool allowNegativeStock,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            INSERT INTO dbo.T_Ventas
                (TenantId, IdTienda, Prefijo, Consecutivo, IdCliente, IdVendedor, IdMetodoPago,
                 Estado, IdAperturaCierreCaja, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, @Prefijo, @Consecutivo, @IdCliente, @IdVendedor, @IdMetodoPago,
                 @Estado, @IdAperturaCierreCaja, @CreationDate, @IdUserAction);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var idVenta = await session.Connection.QuerySingleAsync<int>(
            session.Command(headerSql, new
            {
                sale.IdTienda,
                sale.Prefijo,
                sale.Consecutivo,
                sale.IdCliente,
                sale.IdVendedor,
                sale.IdMetodoPago,
                sale.Estado,
                sale.IdAperturaCierreCaja,
                sale.CreationDate,
                IdUserAction = idUserAction
            }, cancellationToken));

        const string detailSql = """
            INSERT INTO dbo.T_DetalleVenta
                (TenantId, IdTienda, IdVenta, IdProducto, Sku, CodigoBarras, NombreProducto, Cantidad,
                 CantidadBase, IdPresentacion, NombrePresentacion, FactorPresentacion,
                 UnidadMedida, PrecioUnitario, CostoUnitario, Descuento, Impuesto,
                 NombreTributo, CodigoLote, FechaVencimiento, IdPromocion, NombrePromocion,
                 TipoPromocion, ValorPromocion, FinPromocion, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, @IdVenta, @IdProducto, @Sku, @CodigoBarras, @NombreProducto, @Cantidad,
                 @CantidadBase, @IdPresentacion, @NombrePresentacion, @FactorPresentacion,
                 @UnidadMedida, @PrecioUnitario, @CostoUnitario, @Descuento, @Impuesto,
                 @NombreTributo, @CodigoLote, @FechaVencimiento, @IdPromocion, @NombrePromocion,
                 @TipoPromocion, @ValorPromocion, @FinPromocion, @CreationDate, @IdUserAction);
            """;

        foreach (var line in sale.Lines)
        {
            await session.Connection.ExecuteAsync(
                session.Command(detailSql, new
                {
                    sale.IdTienda,
                    IdVenta = idVenta,
                    line.IdProducto,
                    line.Sku,
                    CodigoBarras = line.Barcode,
                    NombreProducto = line.ProductName,
                    Cantidad = line.Quantity,
                    CantidadBase = line.BaseQuantity,
                    line.IdPresentacion,
                    NombrePresentacion = line.PresentationName,
                    FactorPresentacion = line.FactorBase,
                    UnidadMedida = line.PresentationName,
                    PrecioUnitario = line.UnitPrice,
                    CostoUnitario = line.Cost,
                    Descuento = line.DiscountAmount,
                    Impuesto = line.TaxAmount,
                    NombreTributo = line.TaxName,
                    CodigoLote = line.Lot,
                    FechaVencimiento = line.Expiration,
                    line.IdPromocion,
                    NombrePromocion = line.NombrePromocion,
                    line.TipoPromocion,
                    line.ValorPromocion,
                    FinPromocion = line.FinPromocion,
                    CreationDate = sale.CreationDate,
                    IdUserAction = idUserAction
                }, cancellationToken));
        }

        const string paymentSql = """
            INSERT INTO dbo.T_PagosVenta
                (TenantId, IdTienda, IdVenta, IdMetodoPago, Recibido, Monto, Referencia, IdBanco,
                 CreationDate, IdUserAction, IdSeparadoAbono)
            VALUES
                (@TenantId, @IdTienda, @IdVenta, @IdMetodoPago, @Recibido, @Monto, @Referencia, @IdBanco,
                 @CreationDate, @IdUserAction, @IdSeparadoAbono);
            """;

        foreach (var payment in sale.Payments)
        {
            await session.Connection.ExecuteAsync(
                session.Command(paymentSql, new
                {
                    sale.IdTienda,
                    IdVenta = idVenta,
                    payment.IdMetodoPago,
                    Recibido = payment.Received,
                    Monto = payment.Amount,
                    Referencia = payment.Reference,
                    payment.IdBanco,
                    payment.IdSeparadoAbono,
                    CreationDate = sale.CreationDate,
                    IdUserAction = idUserAction
                }, cancellationToken));
        }

        var decrementSql = allowNegativeStock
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

        foreach (var (idProducto, allocation) in decrements)
        {
            var parameters = new
            {
                sale.IdTienda,
                IdProducto = idProducto,
                allocation.Lot,
                allocation.Expiration,
                Quantity = allocation.Quantity,
                Cost = allocation.Cost
            };

            var affected = await session.Connection.ExecuteAsync(
                session.Command(decrementSql, parameters, cancellationToken));

            if (affected == 0 && allowNegativeStock)
            {
                affected = await session.Connection.ExecuteAsync(
                    session.Command(insertNegativeSql, parameters, cancellationToken));
            }

            if (affected != 1)
            {
                throw new InvalidOperationException(
                    $"No hay stock suficiente para el producto {idProducto}, lote {allocation.Lot}.");
            }
        }

        return idVenta;
    }

    public async Task<IReadOnlyList<SaleListItem>> ListAsync(
        int tenantId,
        int idTienda,
        int? idUser,
        string? term,
        DateTime? from,
        DateTime? to,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                   v.IdVenta,
                   CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) AS Number,
                   v.CreationDate,
                   COALESCE(NULLIF(LTRIM(RTRIM(c.NombreRazonSocial)), N''), c.NumeroDocumento, N'-') AS ClientName,
                   COALESCE(
                       NULLIF(LTRIM(RTRIM(COALESCE(vd.Nombre, N'') + N' ' + COALESCE(vd.Apellido, N''))), N''),
                       vd.NumeroDocumento,
                       N'-') AS SellerName,
                   COALESCE(mp.Nombre, N'-') AS PaymentMethodName,
                   ISNULL(v.Estado, N'') AS Estado,
                   ISNULL(tot.Total, 0) AS Total,
                   ISNULL(pay.Paid, 0) AS Paid,
                   COALESCE(NULLIF(LTRIM(RTRIM(u.UserName)), N''), N'-') AS UserActionName,
                   ISNULL(cred.CreditedTotal, 0) AS CreditedTotal
            FROM dbo.T_Ventas v
            LEFT JOIN dbo.T_Cliente c
              ON c.IdCliente = v.IdCliente
             AND c.TenantId = v.TenantId
            LEFT JOIN dbo.T_Vendedor vd
              ON vd.IdVendedor = v.IdVendedor
             AND vd.TenantId = v.TenantId
            LEFT JOIN dbo.T_User u
              ON u.IdUser = v.IdUserAction
             AND u.TenantId = v.TenantId
            LEFT JOIN dbo.T_MetodoPago mp
              ON mp.IdMetodoPago = v.IdMetodoPago
            OUTER APPLY (
                SELECT SUM(dv.PrecioUnitario * dv.Cantidad - ISNULL(dv.Descuento, 0) + ISNULL(dv.Impuesto, 0)) AS Total
                FROM dbo.T_DetalleVenta dv
                WHERE dv.IdVenta = v.IdVenta
                  AND dv.TenantId = v.TenantId
            ) tot
            OUTER APPLY (
                SELECT SUM(pv.Monto) AS Paid
                FROM dbo.T_PagosVenta pv
                WHERE pv.IdVenta = v.IdVenta
                  AND pv.TenantId = v.TenantId
            ) pay
            OUTER APPLY (
                SELECT SUM(nd.PrecioUnitario * nd.Cantidad - ISNULL(nd.Descuento, 0) + ISNULL(nd.Impuesto, 0)) AS CreditedTotal
                FROM dbo.T_NotaCredito nc
                INNER JOIN dbo.T_NotaCreditoDetalle nd
                    ON nd.TenantId = nc.TenantId
                   AND nd.IdNotaCredito = nc.IdNotaCredito
                WHERE nc.TenantId = v.TenantId
                  AND nc.IdVenta = v.IdVenta
                  AND ISNULL(nc.Estado, N'') <> N'ANULADA'
            ) cred
            WHERE v.TenantId = @TenantId
              AND v.IdTienda = @idTienda
              AND (@idUser IS NULL OR v.IdUserAction = @idUser)
              AND (@from IS NULL OR v.CreationDate >= @from)
              AND (@to IS NULL OR v.CreationDate < DATEADD(day, 1, @to))
              AND (
                    @term IS NULL
                    OR @term = N''
                    OR CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) LIKE N'%' + @term + N'%'
                    OR EXISTS (
                        SELECT 1
                        FROM dbo.T_DetalleVenta dvf
                        WHERE dvf.TenantId = v.TenantId
                          AND dvf.IdVenta = v.IdVenta
                          AND (
                                dvf.IdProducto = TRY_CONVERT(int, @term)
                                OR ISNULL(dvf.Sku, N'') LIKE N'%' + @term + N'%'
                                OR ISNULL(dvf.CodigoBarras, N'') LIKE N'%' + @term + N'%'
                                OR ISNULL(dvf.NombreProducto, N'') LIKE N'%' + @term + N'%'
                          )
                    )
              )
            ORDER BY v.CreationDate DESC, v.IdVenta DESC;
            """;

        var rows = await session.Connection.QueryAsync<SaleListItem>(
            session.Command(sql, new { TenantId = tenantId, idTienda, idUser, term, from, to, take }, cancellationToken));
        return rows.ToList();
    }

    public async Task<SaleDetailDto?> GetByIdAsync(
        int tenantId,
        int idTienda,
        int idVenta,
        int? idUser,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            SELECT
                   v.IdVenta,
                   CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) AS Number,
                   v.CreationDate,
                   COALESCE(NULLIF(LTRIM(RTRIM(c.NombreRazonSocial)), N''), c.NumeroDocumento, N'-') AS ClientName,
                   COALESCE(
                       NULLIF(LTRIM(RTRIM(COALESCE(vd.Nombre, N'') + N' ' + COALESCE(vd.Apellido, N''))), N''),
                       vd.NumeroDocumento,
                       N'-') AS SellerName,
                   COALESCE(NULLIF(LTRIM(RTRIM(u.UserName)), N''), N'-') AS UserActionName,
                   COALESCE(mp.Nombre, N'-') AS PaymentMethodName,
                   ISNULL(v.Estado, N'') AS Estado
            FROM dbo.T_Ventas v
            LEFT JOIN dbo.T_Cliente c
              ON c.IdCliente = v.IdCliente
             AND c.TenantId = v.TenantId
            LEFT JOIN dbo.T_Vendedor vd
              ON vd.IdVendedor = v.IdVendedor
             AND vd.TenantId = v.TenantId
            LEFT JOIN dbo.T_User u
              ON u.IdUser = v.IdUserAction
             AND u.TenantId = v.TenantId
            LEFT JOIN dbo.T_MetodoPago mp
              ON mp.IdMetodoPago = v.IdMetodoPago
            WHERE v.TenantId = @TenantId
              AND v.IdTienda = @idTienda
              AND v.IdVenta = @idVenta
              AND (@idUser IS NULL OR v.IdUserAction = @idUser);
            """;

        var header = await session.Connection.QuerySingleOrDefaultAsync<SaleDetailHeaderRow>(
            session.Command(headerSql, new { TenantId = tenantId, idTienda, idVenta, idUser }, cancellationToken));
        if (header is null)
        {
            return null;
        }

        const string linesSql = """
            SELECT
                   dv.IdProducto,
                   ISNULL(dv.Sku, N'') AS Sku,
                   ISNULL(dv.CodigoBarras, N'') AS Barcode,
                   ISNULL(dv.NombreProducto, N'') AS ProductName,
                   dv.Cantidad AS Quantity,
                   ISNULL(dv.CantidadBase, dv.Cantidad) AS BaseQuantity,
                   dv.IdPresentacion,
                   ISNULL(dv.NombrePresentacion, N'') AS PresentationName,
                   ISNULL(dv.FactorPresentacion, 1) AS FactorBase,
                   dv.PrecioUnitario AS UnitPrice,
                   ISNULL(dv.CostoUnitario, 0) AS Cost,
                   ISNULL(dv.Descuento, 0) AS DiscountAmount,
                   ISNULL(dv.Impuesto, 0) AS TaxAmount,
                   ISNULL(dv.NombreTributo, N'') AS TaxName,
                   CAST(dv.FechaVencimiento AS DATE) AS Expiration,
                   ISNULL(NULLIF(LTRIM(RTRIM(dv.CodigoLote)), N''), N'N/A') AS Lot,
                   dv.IdPromocion,
                   ISNULL(dv.NombrePromocion, N'') AS NombrePromocion,
                   ISNULL(dv.TipoPromocion, N'') AS TipoPromocion,
                   dv.ValorPromocion,
                   CAST(dv.FinPromocion AS DATE) AS FinPromocion
            FROM dbo.T_DetalleVenta dv
            WHERE dv.TenantId = @TenantId
              AND dv.IdVenta = @idVenta
            ORDER BY dv.IdDetalleVenta;
            """;

        var lineRows = (await session.Connection.QueryAsync<SaleDetailLineRow>(
            session.Command(linesSql, new { TenantId = tenantId, idVenta }, cancellationToken))).ToList();
        var lines = lineRows.Select(x => new SaleDetailLineDto(
            x.IdProducto,
            x.Sku,
            x.Barcode,
            x.ProductName,
            x.Quantity,
            x.UnitPrice,
            x.Cost,
            x.DiscountAmount,
            x.TaxAmount,
            x.TaxName,
            x.Expiration.HasValue ? DateOnly.FromDateTime(x.Expiration.Value) : null,
            x.Lot,
            x.PresentationName,
            x.FactorBase,
            x.BaseQuantity,
            x.IdPromocion,
            x.NombrePromocion,
            x.TipoPromocion,
            x.ValorPromocion,
            x.FinPromocion.HasValue ? DateOnly.FromDateTime(x.FinPromocion.Value) : null)).ToList();

        const string paymentsSql = """
            SELECT
                   pv.IdMetodoPago,
                   COALESCE(mp.Nombre, N'-') AS MethodName,
                   ISNULL(pv.IdBanco, 1) AS IdBanco,
                   COALESCE(b.Nombre, N'-') AS BankName,
                   pv.Monto AS Amount,
                   ISNULL(pv.Recibido, 0) AS Received,
                   pv.Referencia AS Reference,
                   COALESCE(mp.Codigo, N'') AS MethodCode,
                   pv.CreationDate AS CreatedAt
            FROM dbo.T_PagosVenta pv
            LEFT JOIN dbo.T_MetodoPago mp
              ON mp.IdMetodoPago = pv.IdMetodoPago
            LEFT JOIN dbo.T_Bancos b
              ON b.IdBanco = pv.IdBanco
            WHERE pv.TenantId = @TenantId
              AND pv.IdVenta = @idVenta
            ORDER BY pv.IdPagoVenta;
            """;

        var payments = (await session.Connection.QueryAsync<SaleDetailPaymentDto>(
            session.Command(paymentsSql, new { TenantId = tenantId, idVenta }, cancellationToken))).ToList();

        var total = decimal.Round(lines.Sum(x => x.UnitPrice * x.Quantity - x.DiscountAmount + x.TaxAmount), 2, MidpointRounding.AwayFromZero);
        var paid = decimal.Round(payments.Sum(x => x.Amount), 2, MidpointRounding.AwayFromZero);

        return new SaleDetailDto(
            header.IdVenta,
            header.Number,
            header.CreationDate,
            header.ClientName,
            header.SellerName,
            header.PaymentMethodName,
            header.Estado,
            total,
            paid,
            lines,
            payments,
            header.UserActionName);
    }

    public async Task<IReadOnlyList<SaleHistoryDetailDto>> GetDetailsByIdsAsync(
        int tenantId,
        int idTienda,
        IReadOnlyList<int> ids,
        int? idUser,
        CancellationToken cancellationToken)
    {
        if (ids.Count == 0)
        {
            return [];
        }

        const string headersSql = """
            SELECT
                   v.IdVenta,
                   CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) AS Number,
                   v.CreationDate,
                   COALESCE(NULLIF(LTRIM(RTRIM(c.NombreRazonSocial)), N''), c.NumeroDocumento, N'-') AS ClientName,
                   COALESCE(
                       NULLIF(LTRIM(RTRIM(COALESCE(vd.Nombre, N'') + N' ' + COALESCE(vd.Apellido, N''))), N''),
                       vd.NumeroDocumento,
                       N'-') AS SellerName,
                   COALESCE(NULLIF(LTRIM(RTRIM(u.UserName)), N''), N'-') AS UserActionName,
                   COALESCE(mp.Nombre, N'-') AS PaymentMethodName,
                   ISNULL(v.Estado, N'') AS Estado
            FROM dbo.T_Ventas v
            LEFT JOIN dbo.T_Cliente c
              ON c.IdCliente = v.IdCliente
             AND c.TenantId = v.TenantId
            LEFT JOIN dbo.T_Vendedor vd
              ON vd.IdVendedor = v.IdVendedor
             AND vd.TenantId = v.TenantId
            LEFT JOIN dbo.T_User u
              ON u.IdUser = v.IdUserAction
             AND u.TenantId = v.TenantId
            LEFT JOIN dbo.T_MetodoPago mp
              ON mp.IdMetodoPago = v.IdMetodoPago
            WHERE v.TenantId = @TenantId
              AND v.IdTienda = @idTienda
              AND v.IdVenta IN @ids
              AND (@idUser IS NULL OR v.IdUserAction = @idUser)
            ORDER BY v.CreationDate DESC, v.IdVenta DESC;
            """;

        const string linesSql = """
            SELECT
                   dv.IdVenta,
                   dv.IdProducto,
                   ISNULL(dv.Sku, N'') AS Sku,
                   ISNULL(dv.CodigoBarras, N'') AS Barcode,
                   ISNULL(dv.NombreProducto, N'') AS ProductName,
                   dv.Cantidad AS Quantity,
                   ISNULL(dv.CantidadBase, dv.Cantidad) AS BaseQuantity,
                   dv.IdPresentacion,
                   ISNULL(dv.NombrePresentacion, N'') AS PresentationName,
                   ISNULL(dv.FactorPresentacion, 1) AS FactorBase,
                   dv.PrecioUnitario AS UnitPrice,
                   ISNULL(dv.CostoUnitario, 0) AS Cost,
                   ISNULL(dv.Descuento, 0) AS DiscountAmount,
                   ISNULL(dv.Impuesto, 0) AS TaxAmount,
                   ISNULL(dv.NombreTributo, N'') AS TaxName,
                   CAST(dv.FechaVencimiento AS DATE) AS Expiration,
                   ISNULL(NULLIF(LTRIM(RTRIM(dv.CodigoLote)), N''), N'N/A') AS Lot,
                   dv.IdPromocion,
                   ISNULL(dv.NombrePromocion, N'') AS NombrePromocion,
                   ISNULL(dv.TipoPromocion, N'') AS TipoPromocion,
                   dv.ValorPromocion,
                   CAST(dv.FinPromocion AS DATE) AS FinPromocion
            FROM dbo.T_DetalleVenta dv
            WHERE dv.TenantId = @TenantId
              AND dv.IdVenta IN @ids
            ORDER BY dv.IdVenta, dv.IdDetalleVenta;
            """;

        var parameters = new { TenantId = tenantId, idTienda, ids, idUser };

        var headers = (await session.Connection.QueryAsync<SaleDetailHeaderRow>(
            session.Command(headersSql, parameters, cancellationToken))).ToList();

        var lineRows = (await session.Connection.QueryAsync<SaleHistoryLineRow>(
            session.Command(linesSql, parameters, cancellationToken))).ToList();

        var linesBySale = lineRows
            .GroupBy(row => row.IdVenta)
            .ToDictionary(
                group => group.Key,
                group => (IReadOnlyList<SaleDetailLineDto>)group
                    .Select(row => new SaleDetailLineDto(
                        row.IdProducto,
                        row.Sku,
                        row.Barcode,
                        row.ProductName,
                        row.Quantity,
                        row.UnitPrice,
                        row.Cost,
                        row.DiscountAmount,
                        row.TaxAmount,
                        row.TaxName,
                        row.Expiration.HasValue ? DateOnly.FromDateTime(row.Expiration.Value) : null,
                        row.Lot,
                        row.PresentationName,
                        row.FactorBase,
                        row.BaseQuantity,
                        row.IdPromocion,
                        row.NombrePromocion,
                        row.TipoPromocion,
                        row.ValorPromocion,
                        row.FinPromocion.HasValue ? DateOnly.FromDateTime(row.FinPromocion.Value) : null))
                    .ToList());

        return headers.Select(header =>
        {
            var lines = linesBySale.TryGetValue(header.IdVenta, out var saleLines)
                ? saleLines
                : [];
            var total = decimal.Round(
                lines.Sum(line => line.UnitPrice * line.Quantity - line.DiscountAmount + line.TaxAmount),
                2,
                MidpointRounding.AwayFromZero);

            return new SaleHistoryDetailDto(
                header.IdVenta,
                header.Number,
                header.CreationDate,
                header.ClientName,
                header.SellerName,
                header.UserActionName,
                header.PaymentMethodName,
                header.Estado,
                total,
                lines);
        }).ToList();
    }

    private sealed record SaleDetailHeaderRow(
        int IdVenta,
        string Number,
        DateTime CreationDate,
        string ClientName,
        string SellerName,
        string UserActionName,
        string PaymentMethodName,
        string Estado);

    private sealed record SaleDetailLineRow(
        int IdProducto,
        string Sku,
        string Barcode,
        string ProductName,
        decimal Quantity,
        decimal BaseQuantity,
        int? IdPresentacion,
        string PresentationName,
        decimal FactorBase,
        decimal UnitPrice,
        decimal Cost,
        decimal DiscountAmount,
        decimal TaxAmount,
        string TaxName,
        DateTime? Expiration,
        string Lot,
        int? IdPromocion,
        string NombrePromocion,
        string TipoPromocion,
        decimal? ValorPromocion,
        DateTime? FinPromocion);

    private sealed record SaleHistoryLineRow(
        int IdVenta,
        int IdProducto,
        string Sku,
        string Barcode,
        string ProductName,
        decimal Quantity,
        decimal BaseQuantity,
        int? IdPresentacion,
        string PresentationName,
        decimal FactorBase,
        decimal UnitPrice,
        decimal Cost,
        decimal DiscountAmount,
        decimal TaxAmount,
        string TaxName,
        DateTime? Expiration,
        string Lot,
        int? IdPromocion,
        string NombrePromocion,
        string TipoPromocion,
        decimal? ValorPromocion,
        DateTime? FinPromocion);
}
