using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.Quotations;
using Sbx.Domain.Sales;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.Quotations;

public sealed class QuotationRepository(IDbSession session) : IQuotationRepository
{
    public async Task<Quotation?> GetByIdAsync(
        int tenantId,
        int idTienda,
        int idCotizacion,
        int? idUser,
        bool forUpdate,
        CancellationToken cancellationToken)
    {
        var hint = forUpdate ? " WITH (UPDLOCK, HOLDLOCK)" : string.Empty;
        var headerSql = $"""
            SELECT
                c.IdCotizacion AS Id,
                c.TenantId,
                c.IdTienda,
                c.IdCliente,
                c.IdVendedor,
                ISNULL(c.Prefijo, N'') AS Prefijo,
                ISNULL(c.Consecutivo, 0) AS Consecutivo,
                ISNULL(c.Estado, N'PENDIENTE') AS Estado,
                c.IdVenta,
                ISNULL(c.DiasVencimiento, 0) AS DiasVencimiento,
                ISNULL(c.CreationDate, SYSUTCDATETIME()) AS CreationDate,
                c.FechaVencimiento,
                c.UpdateDate,
                c.IdUserAction
            FROM dbo.T_Cotizacion c{hint}
            WHERE c.TenantId = @TenantId
              AND c.IdTienda = @idTienda
              AND c.IdCotizacion = @idCotizacion
              AND (@idUser IS NULL OR c.IdUserAction = @idUser);
            """;

        var header = await session.Connection.QuerySingleOrDefaultAsync<QuotationHeaderRow>(
            session.Command(headerSql, new { TenantId = tenantId, idTienda, idCotizacion, idUser }, cancellationToken));
        if (header is null)
        {
            return null;
        }

        var lines = await LoadLinesAsync(tenantId, idCotizacion, cancellationToken);
        return new Quotation
        {
            Id = header.Id,
            TenantId = header.TenantId,
            IdTienda = header.IdTienda,
            IdCliente = header.IdCliente,
            IdVendedor = header.IdVendedor,
            Prefijo = header.Prefijo,
            Consecutivo = header.Consecutivo,
            Estado = header.Estado,
            IdVenta = header.IdVenta,
            DiasVencimiento = header.DiasVencimiento,
            CreationDate = header.CreationDate,
            FechaVencimiento = header.FechaVencimiento,
            UpdateDate = header.UpdateDate,
            IdUserAction = header.IdUserAction,
            Lines = lines
        };
    }

    public async Task<IReadOnlyList<QuotationListItem>> ListAsync(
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
                c.IdCotizacion,
                CONCAT(ISNULL(c.Prefijo, N''), CAST(ISNULL(c.Consecutivo, 0) AS NVARCHAR(30))) AS Number,
                ISNULL(c.CreationDate, SYSUTCDATETIME()) AS CreationDate,
                c.FechaVencimiento,
                COALESCE(NULLIF(LTRIM(RTRIM(cl.NombreRazonSocial)), N''), cl.NumeroDocumento, N'-') AS ClientName,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(COALESCE(vd.Nombre, N'') + N' ' + COALESCE(vd.Apellido, N''))), N''),
                    vd.NumeroDocumento,
                    N'-') AS SellerName,
                ISNULL(c.Estado, N'PENDIENTE') AS Estado,
                c.IdVenta,
                CASE WHEN v.IdVenta IS NULL THEN NULL
                     ELSE CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) END AS SaleNumber,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(COALESCE(u.Name, N'') + N' ' + COALESCE(u.LastName, N''))), N''),
                    u.UserName,
                    N'-') AS UserName,
                ISNULL(tot.Total, 0) AS Total
            FROM dbo.T_Cotizacion c
            LEFT JOIN dbo.T_Cliente cl
                ON cl.IdCliente = c.IdCliente
               AND cl.TenantId = c.TenantId
            LEFT JOIN dbo.T_Vendedor vd
                ON vd.IdVendedor = c.IdVendedor
               AND vd.TenantId = c.TenantId
            LEFT JOIN dbo.T_Ventas v
                ON v.IdVenta = c.IdVenta
               AND v.TenantId = c.TenantId
            LEFT JOIN dbo.T_User u
                ON u.IdUser = c.IdUserAction
               AND u.TenantId = c.TenantId
            OUTER APPLY (
                SELECT SUM(d.PrecioUnitario * d.Cantidad - ISNULL(d.Descuento, 0) + ISNULL(d.Impuesto, 0)) AS Total
                FROM dbo.T_DetalleCotizacion d
                WHERE d.IdCotizacion = c.IdCotizacion
                  AND d.TenantId = c.TenantId
            ) tot
            WHERE c.TenantId = @TenantId
              AND c.IdTienda = @idTienda
              AND (@idUser IS NULL OR c.IdUserAction = @idUser)
              AND (@from IS NULL OR c.CreationDate >= @from)
              AND (@to IS NULL OR c.CreationDate < DATEADD(day, 1, @to))
              AND (
                    @term IS NULL
                    OR @term = N''
                    OR CONCAT(ISNULL(c.Prefijo, N''), CAST(ISNULL(c.Consecutivo, 0) AS NVARCHAR(30))) LIKE N'%' + @term + N'%'
                    OR ISNULL(cl.NombreRazonSocial, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(cl.NumeroDocumento, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(vd.Nombre, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(vd.Apellido, N'') LIKE N'%' + @term + N'%'
                    OR EXISTS (
                        SELECT 1
                        FROM dbo.T_DetalleCotizacion df
                        WHERE df.TenantId = c.TenantId
                          AND df.IdCotizacion = c.IdCotizacion
                          AND (
                                ISNULL(df.CodigoBarras, N'') LIKE N'%' + @term + N'%'
                                OR ISNULL(df.Sku, N'') LIKE N'%' + @term + N'%'
                                OR ISNULL(df.NombreProducto, N'') LIKE N'%' + @term + N'%'
                          )
                    )
              )
            ORDER BY c.CreationDate DESC, c.IdCotizacion DESC;
            """;

        var rows = await session.Connection.QueryAsync<QuotationListRow>(
            session.Command(sql, new { TenantId = tenantId, idTienda, idUser, term, from, to, take }, cancellationToken));
        return rows.Select(row => new QuotationListItem(
            row.IdCotizacion,
            row.Number,
            row.CreationDate,
            row.FechaVencimiento,
            string.IsNullOrWhiteSpace(row.ClientName) ? "-" : row.ClientName,
            string.IsNullOrWhiteSpace(row.SellerName) ? "-" : row.SellerName,
            row.Estado,
            row.IdVenta,
            row.SaleNumber,
            string.IsNullOrWhiteSpace(row.UserName) ? "-" : row.UserName,
            row.Total)).ToList();
    }

    public async Task<QuotationDetailDto?> GetDetailAsync(
        int tenantId,
        int idTienda,
        int idCotizacion,
        int? idUser,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            SELECT
                c.IdCotizacion,
                CONCAT(ISNULL(c.Prefijo, N''), CAST(ISNULL(c.Consecutivo, 0) AS NVARCHAR(30))) AS Number,
                c.IdTienda,
                c.IdCliente,
                COALESCE(NULLIF(LTRIM(RTRIM(cl.NombreRazonSocial)), N''), cl.NumeroDocumento, N'-') AS ClientName,
                c.IdVendedor,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(COALESCE(vd.Nombre, N'') + N' ' + COALESCE(vd.Apellido, N''))), N''),
                    vd.NumeroDocumento,
                    N'-') AS SellerName,
                ISNULL(c.Estado, N'PENDIENTE') AS Estado,
                c.IdVenta,
                CASE WHEN v.IdVenta IS NULL THEN NULL
                     ELSE CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) END AS SaleNumber,
                ISNULL(c.DiasVencimiento, 0) AS DiasVencimiento,
                ISNULL(c.CreationDate, SYSUTCDATETIME()) AS CreationDate,
                c.FechaVencimiento,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(COALESCE(u.Name, N'') + N' ' + COALESCE(u.LastName, N''))), N''),
                    u.UserName,
                    N'-') AS UserName
            FROM dbo.T_Cotizacion c
            LEFT JOIN dbo.T_Cliente cl
                ON cl.IdCliente = c.IdCliente
               AND cl.TenantId = c.TenantId
            LEFT JOIN dbo.T_Vendedor vd
                ON vd.IdVendedor = c.IdVendedor
               AND vd.TenantId = c.TenantId
            LEFT JOIN dbo.T_Ventas v
                ON v.IdVenta = c.IdVenta
               AND v.TenantId = c.TenantId
            LEFT JOIN dbo.T_User u
                ON u.IdUser = c.IdUserAction
               AND u.TenantId = c.TenantId
            WHERE c.TenantId = @TenantId
              AND c.IdTienda = @idTienda
              AND c.IdCotizacion = @idCotizacion
              AND (@idUser IS NULL OR c.IdUserAction = @idUser);
            """;

        var header = await session.Connection.QuerySingleOrDefaultAsync<QuotationDetailHeaderRow>(
            session.Command(headerSql, new { TenantId = tenantId, idTienda, idCotizacion, idUser }, cancellationToken));
        if (header is null)
        {
            return null;
        }

        var lines = await LoadDetailLinesAsync(tenantId, idCotizacion, cancellationToken);
        var total = decimal.Round(
            lines.Sum(line => line.Total),
            2,
            MidpointRounding.AwayFromZero);

        return new QuotationDetailDto(
            header.IdCotizacion,
            header.Number,
            header.IdTienda,
            header.IdCliente,
            string.IsNullOrWhiteSpace(header.ClientName) ? "-" : header.ClientName,
            header.IdVendedor,
            string.IsNullOrWhiteSpace(header.SellerName) ? "-" : header.SellerName,
            header.Estado,
            header.IdVenta,
            header.SaleNumber,
            header.DiasVencimiento,
            header.CreationDate,
            header.FechaVencimiento,
            string.IsNullOrWhiteSpace(header.UserName) ? "-" : header.UserName,
            total,
            lines);
    }

    public async Task<QuotationSaleDto?> GetForSaleAsync(
        int tenantId,
        int idTienda,
        int idCotizacion,
        int? idUser,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            SELECT
                c.IdCotizacion,
                CONCAT(ISNULL(c.Prefijo, N''), CAST(ISNULL(c.Consecutivo, 0) AS NVARCHAR(30))) AS Number,
                c.IdCliente,
                ISNULL(cl.NumeroDocumento, N'') AS ClientDocument,
                COALESCE(NULLIF(LTRIM(RTRIM(cl.NombreRazonSocial)), N''), cl.NumeroDocumento, N'') AS ClientName,
                c.IdVendedor,
                ISNULL(c.Estado, N'PENDIENTE') AS Estado,
                c.IdVenta,
                c.FechaVencimiento
            FROM dbo.T_Cotizacion c
            LEFT JOIN dbo.T_Cliente cl
                ON cl.IdCliente = c.IdCliente
               AND cl.TenantId = c.TenantId
            WHERE c.TenantId = @TenantId
              AND c.IdTienda = @idTienda
              AND c.IdCotizacion = @idCotizacion
              AND (@idUser IS NULL OR c.IdUserAction = @idUser);
            """;

        var header = await session.Connection.QuerySingleOrDefaultAsync<QuotationSaleHeaderRow>(
            session.Command(headerSql, new { TenantId = tenantId, idTienda, idCotizacion, idUser }, cancellationToken));
        if (header is null)
        {
            return null;
        }

        const string linesSql = """
            SELECT
                IdProducto,
                Cantidad AS Quantity,
                PrecioUnitario AS UnitPrice,
                ISNULL(Descuento, 0) AS DiscountAmount,
                IdPresentacion,
                ISNULL(NombrePresentacion, N'') AS PresentationName,
                ISNULL(FactorPresentacion, 1) AS FactorBase,
                ISNULL(CantidadBase, Cantidad) AS BaseQuantity,
                IdPromocion,
                ISNULL(NombrePromocion, N'') AS NombrePromocion,
                ISNULL(TipoPromocion, N'') AS TipoPromocion,
                ValorPromocion,
                CAST(FinPromocion AS DATE) AS FinPromocion
            FROM dbo.T_DetalleCotizacion
            WHERE TenantId = @TenantId
              AND IdCotizacion = @idCotizacion
            ORDER BY IdDetalleCotizacion;
            """;

        var rows = (await session.Connection.QueryAsync<QuotationSaleLineRow>(
            session.Command(linesSql, new { TenantId = tenantId, idCotizacion }, cancellationToken))).ToList();

        var lines = rows.Select(row => new QuotationSaleLineDto(
            row.IdProducto,
            row.Quantity,
            row.UnitPrice,
            row.DiscountAmount,
            row.IdPresentacion,
            row.PresentationName,
            row.FactorBase,
            row.BaseQuantity,
            row.IdPromocion,
            row.NombrePromocion,
            row.TipoPromocion,
            row.ValorPromocion,
            row.FinPromocion.HasValue
                ? DateOnly.FromDateTime(row.FinPromocion.Value)
                : null)).ToList();

        return new QuotationSaleDto(
            header.IdCotizacion,
            header.Number,
            header.IdCliente,
            header.ClientDocument,
            header.ClientName,
            header.IdVendedor,
            header.Estado,
            header.IdVenta,
            header.FechaVencimiento,
            lines);
    }

    public async Task<int> CreateAsync(
        Quotation quotation,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            INSERT INTO dbo.T_Cotizacion
                (TenantId, IdTienda, IdCliente, IdVendedor, Prefijo, Consecutivo, Estado, IdVenta,
                 DiasVencimiento, CreationDate, FechaVencimiento, UpdateDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, @IdCliente, @IdVendedor, @Prefijo, @Consecutivo, @Estado, NULL,
                 @DiasVencimiento, @CreationDate, @FechaVencimiento, NULL, @IdUserAction);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var id = await session.Connection.QuerySingleAsync<int>(
            session.Command(headerSql, new
            {
                quotation.IdTienda,
                quotation.IdCliente,
                quotation.IdVendedor,
                quotation.Prefijo,
                quotation.Consecutivo,
                quotation.Estado,
                quotation.DiasVencimiento,
                quotation.CreationDate,
                quotation.FechaVencimiento,
                quotation.IdUserAction
            }, cancellationToken));

        await InsertLinesAsync(id, quotation, cancellationToken);
        return id;
    }

    public async Task<bool> UpdateAsync(
        Quotation quotation,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            UPDATE dbo.T_Cotizacion
            SET IdCliente = @IdCliente,
                IdVendedor = @IdVendedor,
                DiasVencimiento = @DiasVencimiento,
                FechaVencimiento = @FechaVencimiento,
                UpdateDate = @UpdateDate
            WHERE TenantId = @TenantId
              AND IdTienda = @IdTienda
              AND IdCotizacion = @Id
              AND Estado = N'PENDIENTE'
              AND IdVenta IS NULL;
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(headerSql, new
            {
                quotation.Id,
                quotation.IdTienda,
                quotation.IdCliente,
                quotation.IdVendedor,
                quotation.DiasVencimiento,
                quotation.FechaVencimiento,
                quotation.UpdateDate
            }, cancellationToken));
        if (affected != 1)
        {
            return false;
        }

        const string deleteSql = """
            DELETE FROM dbo.T_DetalleCotizacion
            WHERE TenantId = @TenantId
              AND IdCotizacion = @Id;
            """;

        await session.Connection.ExecuteAsync(
            session.Command(deleteSql, new { quotation.Id }, cancellationToken));
        await InsertLinesAsync(quotation.Id, quotation, cancellationToken);
        return true;
    }

    public async Task<bool> CancelAsync(
        int tenantId,
        int idTienda,
        int idCotizacion,
        int? idUser,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Cotizacion
            SET Estado = N'ANULADA',
                UpdateDate = @now
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdCotizacion = @idCotizacion
              AND (@idUser IS NULL OR IdUserAction = @idUser)
              AND Estado = N'PENDIENTE'
              AND IdVenta IS NULL;
            """;

        return await session.Connection.ExecuteAsync(
            session.Command(sql, new { TenantId = tenantId, idTienda, idCotizacion, idUser, now }, cancellationToken)) == 1;
    }

    public async Task<bool> MarkConvertedAsync(
        int tenantId,
        int idTienda,
        int idCotizacion,
        int idVenta,
        int? idUser,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Cotizacion
            SET Estado = N'FACTURADA',
                IdVenta = @idVenta,
                UpdateDate = @now
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdCotizacion = @idCotizacion
              AND (@idUser IS NULL OR IdUserAction = @idUser)
              AND Estado = N'PENDIENTE'
              AND IdVenta IS NULL;
            """;

        return await session.Connection.ExecuteAsync(
            session.Command(sql, new { TenantId = tenantId, idTienda, idCotizacion, idVenta, idUser, now }, cancellationToken)) == 1;
    }

    private async Task<IReadOnlyList<QuotationLine>> LoadLinesAsync(
        int tenantId,
        int idCotizacion,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                IdDetalleCotizacion,
                IdProducto,
                ISNULL(Sku, N'') AS Sku,
                ISNULL(CodigoBarras, N'') AS Barcode,
                ISNULL(NombreProducto, N'') AS ProductName,
                Cantidad AS Quantity,
                ISNULL(CantidadBase, Cantidad) AS BaseQuantity,
                IdPresentacion,
                ISNULL(NombrePresentacion, N'') AS PresentationName,
                ISNULL(FactorPresentacion, 1) AS FactorBase,
                ISNULL(UnidadMedida, N'') AS UnitOfMeasure,
                PrecioUnitario AS UnitPrice,
                ISNULL(CostoUnitario, 0) AS Cost,
                ISNULL(Descuento, 0) AS DiscountAmount,
                ISNULL(NombreTributo, N'') AS TaxName,
                ISNULL(Impuesto, 0) AS TaxAmount,
                IdPromocion,
                ISNULL(NombrePromocion, N'') AS NombrePromocion,
                ISNULL(TipoPromocion, N'') AS TipoPromocion,
                ValorPromocion,
                CAST(FinPromocion AS DATE) AS FinPromocion
            FROM dbo.T_DetalleCotizacion
            WHERE TenantId = @TenantId
              AND IdCotizacion = @idCotizacion
            ORDER BY IdDetalleCotizacion;
            """;

        var rows = await session.Connection.QueryAsync<QuotationDetailLineRow>(
            session.Command(sql, new { TenantId = tenantId, idCotizacion }, cancellationToken));
        return rows.Select(row => new QuotationLine
        {
            Id = row.IdDetalleCotizacion,
            IdProducto = row.IdProducto,
            Sku = row.Sku,
            Barcode = row.Barcode,
            ProductName = row.ProductName,
            Quantity = row.Quantity,
            BaseQuantity = row.BaseQuantity,
            IdPresentacion = row.IdPresentacion,
            IdPromocion = row.IdPromocion,
            NombrePromocion = row.NombrePromocion,
            TipoPromocion = row.TipoPromocion,
            ValorPromocion = row.ValorPromocion,
            FinPromocion = row.FinPromocion.HasValue
                ? DateOnly.FromDateTime(row.FinPromocion.Value)
                : null,
            PresentationName = row.PresentationName,
            FactorBase = row.FactorBase,
            UnitOfMeasure = row.UnitOfMeasure,
            UnitPrice = row.UnitPrice,
            Cost = row.Cost,
            DiscountAmount = row.DiscountAmount,
            TaxName = row.TaxName,
            TaxAmount = row.TaxAmount
        }).ToList();
    }

    private async Task<IReadOnlyList<QuotationDetailLineDto>> LoadDetailLinesAsync(
        int tenantId,
        int idCotizacion,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT
                IdDetalleCotizacion,
                IdProducto,
                ISNULL(Sku, N'') AS Sku,
                ISNULL(CodigoBarras, N'') AS Barcode,
                ISNULL(NombreProducto, N'') AS ProductName,
                Cantidad AS Quantity,
                ISNULL(CantidadBase, Cantidad) AS BaseQuantity,
                IdPresentacion,
                ISNULL(NombrePresentacion, N'') AS PresentationName,
                ISNULL(FactorPresentacion, 1) AS FactorBase,
                ISNULL(UnidadMedida, N'') AS UnitOfMeasure,
                PrecioUnitario AS UnitPrice,
                ISNULL(CostoUnitario, 0) AS Cost,
                ISNULL(Descuento, 0) AS DiscountAmount,
                ISNULL(NombreTributo, N'') AS TaxName,
                ISNULL(Impuesto, 0) AS TaxAmount,
                IdPromocion,
                ISNULL(NombrePromocion, N'') AS NombrePromocion,
                ISNULL(TipoPromocion, N'') AS TipoPromocion,
                ValorPromocion,
                CAST(FinPromocion AS DATE) AS FinPromocion
            FROM dbo.T_DetalleCotizacion
            WHERE TenantId = @TenantId
              AND IdCotizacion = @idCotizacion
            ORDER BY IdDetalleCotizacion;
            """;

        var rows = (await session.Connection.QueryAsync<QuotationDetailLineRow>(
            session.Command(sql, new { TenantId = tenantId, idCotizacion }, cancellationToken))).ToList();
        return rows.Select(row => new QuotationDetailLineDto(
            row.IdDetalleCotizacion,
            row.IdProducto,
            row.Sku,
            row.Barcode,
            row.ProductName,
            row.Quantity,
            row.UnitOfMeasure,
            row.UnitPrice,
            row.Cost,
            row.DiscountAmount,
            row.TaxName,
            row.TaxAmount,
            decimal.Round(
                row.UnitPrice * row.Quantity - row.DiscountAmount + row.TaxAmount,
                2,
                MidpointRounding.AwayFromZero),
            row.PresentationName,
            row.FactorBase,
            row.BaseQuantity,
            row.IdPresentacion,
            row.IdPromocion,
            row.NombrePromocion,
            row.TipoPromocion,
            row.ValorPromocion,
            row.FinPromocion.HasValue ? DateOnly.FromDateTime(row.FinPromocion.Value) : null)).ToList();
    }

    private async Task InsertLinesAsync(
        int idCotizacion,
        Quotation quotation,
        CancellationToken cancellationToken)
    {
        const string sql = """
            INSERT INTO dbo.T_DetalleCotizacion
                (TenantId, IdTienda, IdCotizacion, IdProducto, Sku, CodigoBarras, NombreProducto,
                 Cantidad, CantidadBase, IdPresentacion, NombrePresentacion, FactorPresentacion,
                 UnidadMedida, PrecioUnitario, CostoUnitario, Descuento, Impuesto,
                 NombreTributo, IdPromocion, NombrePromocion, TipoPromocion, ValorPromocion,
                 FinPromocion, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, @IdCotizacion, @IdProducto, @Sku, @Barcode, @ProductName,
                 @Quantity, @BaseQuantity, @IdPresentacion, @PresentationName, @FactorBase,
                 @UnitOfMeasure, @UnitPrice, @Cost, @DiscountAmount, @TaxAmount,
                 @TaxName, @IdPromocion, @NombrePromocion, @TipoPromocion, @ValorPromocion,
                 @FinPromocion, @CreationDate, @IdUserAction);
            """;

        foreach (var line in quotation.Lines)
        {
            await session.Connection.ExecuteAsync(
                session.Command(sql, new
                {
                    quotation.IdTienda,
                    IdCotizacion = idCotizacion,
                    line.IdProducto,
                    line.Sku,
                    Barcode = line.Barcode,
                    ProductName = line.ProductName,
                    line.Quantity,
                    line.BaseQuantity,
                    line.IdPresentacion,
                    line.PresentationName,
                    line.FactorBase,
                    UnitOfMeasure = line.UnitOfMeasure,
                    line.UnitPrice,
                    line.Cost,
                    DiscountAmount = line.DiscountAmount,
                    TaxAmount = line.TaxAmount,
                    TaxName = line.TaxName,
                    line.IdPromocion,
                    NombrePromocion = line.NombrePromocion,
                    line.TipoPromocion,
                    line.ValorPromocion,
                    FinPromocion = line.FinPromocion,
                    CreationDate = quotation.CreationDate,
                    quotation.IdUserAction
                }, cancellationToken));
        }
    }

    private sealed record QuotationHeaderRow(
        int Id,
        int TenantId,
        int IdTienda,
        int? IdCliente,
        int? IdVendedor,
        string Prefijo,
        long Consecutivo,
        string Estado,
        int? IdVenta,
        int DiasVencimiento,
        DateTime CreationDate,
        DateTime? FechaVencimiento,
        DateTime? UpdateDate,
        int? IdUserAction);

    private sealed record QuotationListRow(
        int IdCotizacion,
        string Number,
        DateTime CreationDate,
        DateTime? FechaVencimiento,
        string ClientName,
        string SellerName,
        string Estado,
        int? IdVenta,
        string? SaleNumber,
        string UserName,
        decimal Total);

    private sealed record QuotationDetailHeaderRow(
        int IdCotizacion,
        string Number,
        int IdTienda,
        int? IdCliente,
        string ClientName,
        int? IdVendedor,
        string SellerName,
        string Estado,
        int? IdVenta,
        string? SaleNumber,
        int DiasVencimiento,
        DateTime CreationDate,
        DateTime? FechaVencimiento,
        string UserName);

    private sealed record QuotationDetailLineRow(
        int IdDetalleCotizacion,
        int IdProducto,
        string Sku,
        string Barcode,
        string ProductName,
        decimal Quantity,
        decimal BaseQuantity,
        int? IdPresentacion,
        string PresentationName,
        decimal FactorBase,
        string UnitOfMeasure,
        decimal UnitPrice,
        decimal Cost,
        decimal DiscountAmount,
        string TaxName,
        decimal TaxAmount,
        int? IdPromocion,
        string NombrePromocion,
        string TipoPromocion,
        decimal? ValorPromocion,
        DateTime? FinPromocion);

    private sealed record QuotationSaleLineRow(
        int IdProducto,
        decimal Quantity,
        decimal UnitPrice,
        decimal DiscountAmount,
        int? IdPresentacion,
        string PresentationName,
        decimal FactorBase,
        decimal BaseQuantity,
        int? IdPromocion,
        string NombrePromocion,
        string TipoPromocion,
        decimal? ValorPromocion,
        DateTime? FinPromocion);

    private sealed record QuotationSaleHeaderRow(
        int IdCotizacion,
        string Number,
        int? IdCliente,
        string ClientDocument,
        string ClientName,
        int? IdVendedor,
        string Estado,
        int? IdVenta,
        DateTime? FechaVencimiento);
}
