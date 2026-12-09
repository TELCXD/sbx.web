using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Sales;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Sales;

public sealed class SuspendedSaleRepository(IDbSession session) : ISuspendedSaleRepository
{
    public async Task<int> CreateAsync(
        int idTienda,
        int idUser,
        SuspendedSaleWriteRequest request,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            INSERT INTO dbo.T_Ventas_Suspendidas
                (TenantId, IdTienda, IdCliente, IdVendedor, IdMetodoPago, IdCotizacion,
                 Estado, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @idTienda, @IdCliente, @IdVendedor, @IdMetodoPago, @IdCotizacion,
                 N'SUSPENDIDA', @Now, @idUser);

            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var id = await session.Connection.QuerySingleAsync<int>(
            session.Command(headerSql, new
            {
                idTienda,
                idUser,
                request.IdCliente,
                request.IdVendedor,
                request.IdMetodoPago,
                request.IdCotizacion,
                Now = now
            }, cancellationToken));

        await InsertDetailsAsync(id, idTienda, idUser, request.Lines, now, cancellationToken);
        return id;
    }

    public async Task<bool> UpdateAsync(
        int idTienda,
        int idVentaSuspendida,
        int? idUser,
        int idUserAction,
        SuspendedSaleWriteRequest request,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            UPDATE dbo.T_Ventas_Suspendidas
            SET IdCliente = @IdCliente,
                IdVendedor = @IdVendedor,
                IdMetodoPago = @IdMetodoPago,
                IdCotizacion = @IdCotizacion,
                UpdateDate = @Now
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdVenta_Suspendidas = @idVentaSuspendida
              AND Estado = N'SUSPENDIDA'
              AND (@idUser IS NULL OR IdUserAction = @idUser);
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(headerSql, new
            {
                idTienda,
                idVentaSuspendida,
                idUser,
                request.IdCliente,
                request.IdVendedor,
                request.IdMetodoPago,
                request.IdCotizacion,
                Now = now
            }, cancellationToken));

        if (affected != 1)
        {
            return false;
        }

        const string deleteDetailsSql = """
            DELETE FROM dbo.T_DetalleVenta_Suspendidas
            WHERE TenantId = @TenantId
              AND IdVenta_Suspendidas = @idVentaSuspendida;
            """;

        await session.Connection.ExecuteAsync(
            session.Command(deleteDetailsSql, new { idVentaSuspendida }, cancellationToken));

        await InsertDetailsAsync(
            idVentaSuspendida,
            idTienda,
            idUserAction,
            request.Lines,
            now,
            cancellationToken);

        return true;
    }

    public async Task<SuspendedSaleDto?> GetByIdAsync(
        int idTienda,
        int idVentaSuspendida,
        int? idUser,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            SELECT
                v.IdVenta_Suspendidas AS Id,
                v.IdTienda,
                v.IdCliente,
                COALESCE(NULLIF(LTRIM(RTRIM(c.NombreRazonSocial)), N''), N'-') AS ClientName,
                v.IdVendedor,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(CONCAT(ISNULL(vd.Nombre, N''), N' ', ISNULL(vd.Apellido, N'')))), N''),
                    vd.NumeroDocumento,
                    N'-') AS SellerName,
                v.IdMetodoPago,
                mp.Nombre AS PaymentMethodName,
                v.IdCotizacion,
                CASE WHEN cot.IdCotizacion IS NULL THEN NULL
                     ELSE CONCAT(ISNULL(cot.Prefijo, N''), CAST(cot.Consecutivo AS NVARCHAR(30)))
                END AS QuotationNumber,
                v.Estado AS State,
                v.IdVenta,
                CASE WHEN sale.IdVenta IS NULL THEN NULL
                     ELSE CONCAT(ISNULL(sale.Prefijo, N''), CAST(sale.Consecutivo AS NVARCHAR(30)))
                END AS SaleNumber,
                v.CreationDate AS CreatedAt,
                v.UpdateDate AS UpdatedAt,
                v.IdUserAction AS IdUser,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(CONCAT(ISNULL(u.Name, N''), N' ', ISNULL(u.LastName, N'')))), N''),
                    u.UserName,
                    N'') AS UserName,
                ISNULL(tot.Items, 0) AS Items,
                ISNULL(tot.Total, 0) AS Total
            FROM dbo.T_Ventas_Suspendidas v
            LEFT JOIN dbo.T_Cliente c
              ON c.IdCliente = v.IdCliente
             AND c.TenantId = v.TenantId
            LEFT JOIN dbo.T_Vendedor vd
              ON vd.IdVendedor = v.IdVendedor
             AND vd.TenantId = v.TenantId
            LEFT JOIN dbo.T_MetodoPago mp
              ON mp.IdMetodoPago = v.IdMetodoPago
            LEFT JOIN dbo.T_Cotizacion cot
              ON cot.IdCotizacion = v.IdCotizacion
             AND cot.TenantId = v.TenantId
            LEFT JOIN dbo.T_Ventas sale
              ON sale.IdVenta = v.IdVenta
             AND sale.TenantId = v.TenantId
            LEFT JOIN dbo.T_User u
              ON u.IdUser = v.IdUserAction
             AND u.TenantId = v.TenantId
            OUTER APPLY (
                SELECT
                    SUM(CAST(d.Cantidad AS DECIMAL(18, 2))) AS Items,
                    SUM(d.Cantidad * d.PrecioUnitario - ISNULL(d.Descuento, 0) + ISNULL(d.Impuesto, 0)) AS Total
                FROM dbo.T_DetalleVenta_Suspendidas d
                WHERE d.TenantId = v.TenantId
                  AND d.IdVenta_Suspendidas = v.IdVenta_Suspendidas
            ) tot
            WHERE v.TenantId = @TenantId
              AND v.IdTienda = @idTienda
              AND v.IdVenta_Suspendidas = @idVentaSuspendida
              AND (@idUser IS NULL OR v.IdUserAction = @idUser);
            """;

        var header = await session.Connection.QuerySingleOrDefaultAsync<SuspendedSaleHeaderRow>(
            session.Command(headerSql, new { idTienda, idVentaSuspendida, idUser }, cancellationToken));

        if (header is null)
        {
            return null;
        }

        const string detailsSql = """
            SELECT
                IdProducto,
                Sku,
                CodigoBarras AS Barcode,
                NombreProducto AS ProductName,
                Cantidad AS Quantity,
                ISNULL(CantidadBase, Cantidad) AS BaseQuantity,
                IdPresentacion,
                ISNULL(NombrePresentacion, N'') AS PresentationName,
                ISNULL(FactorPresentacion, 1) AS FactorBase,
                UnidadMedida AS UnitOfMeasure,
                PrecioUnitario AS UnitPrice,
                CostoUnitario AS Cost,
                ISNULL(Descuento, 0) AS DiscountAmount,
                ISNULL(Impuesto, 0) AS TaxAmount,
                NombreTributo AS TaxName,
                CodigoLote AS Lot,
                FechaVencimiento AS Expiration,
                IdPromocion,
                ISNULL(NombrePromocion, N'') AS NombrePromocion,
                ISNULL(TipoPromocion, N'') AS TipoPromocion,
                ValorPromocion,
                CAST(FinPromocion AS DATE) AS FinPromocion
            FROM dbo.T_DetalleVenta_Suspendidas
            WHERE TenantId = @TenantId
              AND IdVenta_Suspendidas = @idVentaSuspendida
            ORDER BY IdDetalleVenta_Suspendidas;
            """;

        var lineRows = await session.Connection.QueryAsync<SuspendedSaleLineRow>(
            session.Command(detailsSql, new { idVentaSuspendida }, cancellationToken));
        var lines = lineRows
            .Select(row => new SuspendedSaleLineDto(
                row.IdProducto,
                row.Sku,
                row.Barcode,
                row.ProductName,
                row.Quantity,
                row.UnitOfMeasure ?? row.PresentationName,
                row.UnitPrice,
                row.Cost,
                row.DiscountAmount,
                row.TaxAmount,
                row.TaxName ?? string.Empty,
                row.IdPresentacion,
                row.FactorBase,
                row.BaseQuantity,
                row.Lot,
                row.Expiration.HasValue
                    ? DateOnly.FromDateTime(row.Expiration.Value)
                    : null,
                row.IdPromocion,
                row.NombrePromocion,
                row.TipoPromocion,
                row.ValorPromocion,
                row.FinPromocion.HasValue ? DateOnly.FromDateTime(row.FinPromocion.Value) : null))
            .ToList();

        return new SuspendedSaleDto(
            header.Id,
            header.IdTienda,
            header.IdCliente,
            header.ClientName,
            header.IdVendedor,
            header.SellerName,
            header.IdMetodoPago,
            header.PaymentMethodName,
            header.IdCotizacion,
            header.QuotationNumber,
            header.State,
            header.IdVenta,
            header.SaleNumber,
            header.CreatedAt,
            header.UpdatedAt,
            header.IdUser,
            header.UserName,
            header.Total,
            header.Items,
            lines.ToList());
    }

    public async Task<IReadOnlyList<SuspendedSaleListItem>> ListAsync(
        int idTienda,
        int? idUser,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                v.IdVenta_Suspendidas AS Id,
                v.CreationDate AS CreatedAt,
                COALESCE(NULLIF(LTRIM(RTRIM(c.NombreRazonSocial)), N''), N'-') AS ClientName,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(CONCAT(ISNULL(vd.Nombre, N''), N' ', ISNULL(vd.Apellido, N'')))), N''),
                    vd.NumeroDocumento,
                    N'-') AS SellerName,
                ISNULL(tot.Items, 0) AS Items,
                ISNULL(tot.Total, 0) AS Total,
                v.IdUserAction AS IdUser,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(CONCAT(ISNULL(u.Name, N''), N' ', ISNULL(u.LastName, N'')))), N''),
                    u.UserName,
                    N'') AS UserName,
                v.Estado AS State,
                v.IdVenta
            FROM dbo.T_Ventas_Suspendidas v
            LEFT JOIN dbo.T_Cliente c
              ON c.IdCliente = v.IdCliente
             AND c.TenantId = v.TenantId
            LEFT JOIN dbo.T_Vendedor vd
              ON vd.IdVendedor = v.IdVendedor
             AND vd.TenantId = v.TenantId
            LEFT JOIN dbo.T_User u
              ON u.IdUser = v.IdUserAction
             AND u.TenantId = v.TenantId
            OUTER APPLY (
                SELECT
                    SUM(CAST(d.Cantidad AS DECIMAL(18, 2))) AS Items,
                    SUM(d.Cantidad * d.PrecioUnitario - ISNULL(d.Descuento, 0) + ISNULL(d.Impuesto, 0)) AS Total
                FROM dbo.T_DetalleVenta_Suspendidas d
                WHERE d.TenantId = v.TenantId
                  AND d.IdVenta_Suspendidas = v.IdVenta_Suspendidas
            ) tot
            WHERE v.TenantId = @TenantId
              AND v.IdTienda = @idTienda
              AND v.Estado = N'SUSPENDIDA'
              AND (@idUser IS NULL OR v.IdUserAction = @idUser)
            ORDER BY v.CreationDate DESC, v.IdVenta_Suspendidas DESC;
            """;

        var rows = await session.Connection.QueryAsync<SuspendedSaleListItem>(
            session.Command(sql, new { idTienda, idUser, take }, cancellationToken));
        return rows.ToList();
    }

    public async Task<int> CountAsync(
        int idTienda,
        int? idUser,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT COUNT(*)
            FROM dbo.T_Ventas_Suspendidas
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND Estado = N'SUSPENDIDA'
              AND (@idUser IS NULL OR IdUserAction = @idUser);
            """;

        return await session.Connection.QuerySingleAsync<int>(
            session.Command(sql, new { idTienda, idUser }, cancellationToken));
    }

    public async Task<bool> MarkInvoicedAsync(
        int idTienda,
        int idVentaSuspendida,
        int idVenta,
        int? idUser,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE v
            SET Estado = N'FACTURADA',
                IdVenta = @idVenta,
                EstadoAt = @Now,
                EstadoBy = @idUserAction,
                UpdateDate = @Now
            FROM dbo.T_Ventas_Suspendidas v
            WHERE v.TenantId = @TenantId
              AND v.IdTienda = @idTienda
              AND v.IdVenta_Suspendidas = @idVentaSuspendida
              AND v.Estado = N'SUSPENDIDA'
              AND (@idUser IS NULL OR v.IdUserAction = @idUser)
              AND EXISTS (
                  SELECT 1
                  FROM dbo.T_Ventas sale
                  WHERE sale.IdVenta = @idVenta
                    AND sale.TenantId = v.TenantId
                    AND sale.IdTienda = v.IdTienda
              );
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                idTienda,
                idVentaSuspendida,
                idVenta,
                idUser,
                idUserAction,
                Now = now
            }, cancellationToken));
        return affected == 1;
    }

    public async Task<bool> CancelAsync(
        int idTienda,
        int idVentaSuspendida,
        int? idUser,
        int idUserAction,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Ventas_Suspendidas
            SET Estado = N'ANULADA',
                EstadoAt = @Now,
                EstadoBy = @idUserAction,
                UpdateDate = @Now
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdVenta_Suspendidas = @idVentaSuspendida
              AND Estado = N'SUSPENDIDA'
              AND (@idUser IS NULL OR IdUserAction = @idUser);
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new
            {
                idTienda,
                idVentaSuspendida,
                idUser,
                idUserAction,
                Now = now
            }, cancellationToken));
        return affected == 1;
    }

    private async Task InsertDetailsAsync(
        int idVentaSuspendida,
        int idTienda,
        int idUser,
        IReadOnlyList<SuspendedSaleLineInput> lines,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_DetalleVenta_Suspendidas
                (TenantId, IdTienda, IdVenta_Suspendidas, IdProducto, Sku, CodigoBarras, NombreProducto,
                 Cantidad, CantidadBase, IdPresentacion, NombrePresentacion, FactorPresentacion,
                 UnidadMedida, PrecioUnitario, CostoUnitario, Descuento,
                 NombreTributo, Impuesto, CodigoLote, FechaVencimiento, IdPromocion,
                 NombrePromocion, TipoPromocion, ValorPromocion, FinPromocion,
                 CreationDate, IdUserAction)
            VALUES
                (@TenantId, @idTienda, @idVentaSuspendida, @IdProducto, @Sku, @Barcode, @ProductName,
                 @Quantity, @BaseQuantity, @IdPresentacion, @PresentationName, @FactorBase,
                 @UnitOfMeasure, @UnitPrice, @Cost, @DiscountAmount,
                 @TaxName, @TaxAmount, @Lot, @Expiration, @IdPromocion, @NombrePromocion,
                 @TipoPromocion, @ValorPromocion, @FinPromocion, @Now, @idUser);
            """;

        foreach (var line in lines)
        {
            await session.Connection.ExecuteAsync(
                session.Command(sql, new
                {
                    idVentaSuspendida,
                    idTienda,
                    idUser,
                    line.IdProducto,
                    line.Sku,
                    line.Barcode,
                    line.ProductName,
                    line.Quantity,
                    line.BaseQuantity,
                    line.IdPresentacion,
                    PresentationName = line.UnitOfMeasure,
                    line.FactorBase,
                    line.UnitOfMeasure,
                    line.UnitPrice,
                    line.Cost,
                    line.DiscountAmount,
                    line.TaxName,
                    line.TaxAmount,
                    line.Lot,
                    Expiration = line.Expiration?.ToDateTime(TimeOnly.MinValue),
                    line.IdPromocion,
                    NombrePromocion = line.NombrePromocion ?? string.Empty,
                    line.TipoPromocion,
                    line.ValorPromocion,
                    FinPromocion = line.FinPromocion,
                    Now = now
                }, cancellationToken));
        }
    }

    private sealed record SuspendedSaleLineRow(
        int IdProducto,
        string? Sku,
        string? Barcode,
        string ProductName,
        decimal Quantity,
        decimal BaseQuantity,
        int? IdPresentacion,
        string? PresentationName,
        decimal FactorBase,
        string? UnitOfMeasure,
        decimal UnitPrice,
        decimal Cost,
        decimal DiscountAmount,
        decimal TaxAmount,
        string? TaxName,
        string? Lot,
        DateTime? Expiration,
        int? IdPromocion,
        string NombrePromocion,
        string TipoPromocion,
        decimal? ValorPromocion,
        DateTime? FinPromocion);

    private sealed record SuspendedSaleHeaderRow(
        int Id,
        int IdTienda,
        int? IdCliente,
        string ClientName,
        int? IdVendedor,
        string SellerName,
        int? IdMetodoPago,
        string? PaymentMethodName,
        int? IdCotizacion,
        string? QuotationNumber,
        string State,
        int? IdVenta,
        string? SaleNumber,
        DateTime CreatedAt,
        DateTime? UpdatedAt,
        int IdUser,
        string UserName,
        decimal Items,
        decimal Total);
}
