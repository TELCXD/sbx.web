using Dapper;
using Sbx.Application.Abstractions;
using Sbx.Application.CreditNotes;
using Sbx.Domain.Sales;
using Sbx.Infrastructure.Data;

namespace Sbx.Infrastructure.CreditNotes;

public sealed class CreditNoteRepository(IDbSession session) : ICreditNoteRepository
{
    public async Task<IReadOnlyList<CreditNoteSaleListItem>> SearchSalesAsync(
        int tenantId,
        int idTienda,
        int? idUser,
        string? term,
        int take,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT TOP (@take)
                v.IdVenta,
                CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) AS Number,
                v.CreationDate,
                COALESCE(NULLIF(LTRIM(RTRIM(c.NombreRazonSocial)), N''), c.NumeroDocumento, N'-') AS ClientName,
                ISNULL(tot.Total, 0) AS Total
            FROM dbo.T_Ventas v
            LEFT JOIN dbo.T_Cliente c
                ON c.IdCliente = v.IdCliente
               AND c.TenantId = v.TenantId
            OUTER APPLY (
                SELECT SUM(dv.PrecioUnitario * dv.Cantidad - ISNULL(dv.Descuento, 0) + ISNULL(dv.Impuesto, 0)) AS Total
                FROM dbo.T_DetalleVenta dv
                WHERE dv.IdVenta = v.IdVenta
                  AND dv.TenantId = v.TenantId
            ) tot
            WHERE v.TenantId = @TenantId
              AND v.IdTienda = @idTienda
              AND v.Estado = N'FACTURADA'
              AND (@idUser IS NULL OR v.IdUserAction = @idUser)
              AND EXISTS (
                  SELECT 1
                  FROM dbo.T_DetalleVenta dvr
                  OUTER APPLY (
                      SELECT SUM(cd.Cantidad) AS CreditedQuantity
                      FROM dbo.T_NotaCreditoDetalle cd
                      INNER JOIN dbo.T_NotaCredito cn
                          ON cn.IdNotaCredito = cd.IdNotaCredito
                         AND cn.TenantId = cd.TenantId
                      WHERE cd.TenantId = dvr.TenantId
                        AND cd.IdDetalleVenta = dvr.IdDetalleVenta
                        AND ISNULL(cn.Estado, N'') <> N'ANULADA'
                  ) credited
                  WHERE dvr.TenantId = v.TenantId
                    AND dvr.IdVenta = v.IdVenta
                    AND dvr.Cantidad > ISNULL(credited.CreditedQuantity, 0)
              )
              AND (
                    @term IS NULL
                    OR @term = N''
                    OR CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) LIKE N'%' + @term + N'%'
                    OR ISNULL(c.NombreRazonSocial, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(c.NumeroDocumento, N'') LIKE N'%' + @term + N'%'
              )
            ORDER BY v.CreationDate DESC, v.IdVenta DESC;
            """;

        var rows = await session.Connection.QueryAsync<CreditNoteSaleListItem>(
            session.Command(sql, new { TenantId = tenantId, idTienda, idUser, term, take }, cancellationToken));
        return rows.ToList();
    }

    public async Task<CreditNoteSaleDto?> GetSaleAsync(
        int tenantId,
        int idTienda,
        int idVenta,
        int? idUser,
        bool forUpdate,
        CancellationToken cancellationToken)
    {
        var hint = forUpdate ? " WITH (UPDLOCK, HOLDLOCK)" : string.Empty;
        var headerSql = $"""
            SELECT
                v.IdVenta,
                CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) AS Number,
                v.CreationDate,
                COALESCE(NULLIF(LTRIM(RTRIM(c.NombreRazonSocial)), N''), c.NumeroDocumento, N'-') AS ClientName,
                COALESCE(
                    NULLIF(LTRIM(RTRIM(COALESCE(vd.Nombre, N'') + N' ' + COALESCE(vd.Apellido, N''))), N''),
                    vd.NumeroDocumento,
                    N'-') AS SellerName,
                ISNULL(v.Estado, N'') AS Estado,
                v.IdMetodoPago AS PaymentMethodId,
                COALESCE(NULLIF(LTRIM(RTRIM(u.UserName)), N''), N'-') AS UserActionName
            FROM dbo.T_Ventas v{hint}
            LEFT JOIN dbo.T_Cliente c
                ON c.IdCliente = v.IdCliente
               AND c.TenantId = v.TenantId
            LEFT JOIN dbo.T_Vendedor vd
                ON vd.IdVendedor = v.IdVendedor
               AND vd.TenantId = v.TenantId
            LEFT JOIN dbo.T_User u
                ON u.IdUser = v.IdUserAction
               AND u.TenantId = v.TenantId
            WHERE v.TenantId = @TenantId
              AND v.IdTienda = @idTienda
              AND v.IdVenta = @idVenta
              AND (@idUser IS NULL OR v.IdUserAction = @idUser);
            """;

        var header = await session.Connection.QuerySingleOrDefaultAsync<SaleHeaderRow>(
            session.Command(headerSql, new { TenantId = tenantId, idTienda, idVenta, idUser }, cancellationToken));
        if (header is null)
        {
            return null;
        }

        const string linesSql = """
            SELECT
                dv.IdDetalleVenta,
                dv.IdProducto,
                ISNULL(dv.Sku, N'') AS Sku,
                ISNULL(dv.CodigoBarras, N'') AS Barcode,
                ISNULL(dv.NombreProducto, N'') AS ProductName,
                dv.Cantidad AS Quantity,
                ISNULL(dv.CantidadBase, dv.Cantidad) AS BaseQuantity,
                dv.IdPresentacion,
                ISNULL(dv.NombrePresentacion, N'') AS PresentationName,
                ISNULL(dv.FactorPresentacion, 1) AS FactorBase,
                ISNULL(dv.UnidadMedida, N'') AS UnitOfMeasure,
                dv.PrecioUnitario AS UnitPrice,
                ISNULL(dv.Descuento, 0) AS DiscountAmount,
                ISNULL(dv.Impuesto, 0) AS TaxAmount,
                ISNULL(dv.NombreTributo, N'') AS TaxName,
                ISNULL(dv.CostoUnitario, 0) AS Cost,
                CAST(dv.FechaVencimiento AS DATE) AS Expiration,
                CAST(ISNULL(p.EsInventariable, 0) AS BIT) AS IsInventoryTracked,
                ISNULL(p.TipoProducto, N'Individual') AS TipoProducto,
                ISNULL(NULLIF(LTRIM(RTRIM(dv.CodigoLote)), N''), N'') AS Lot,
                dv.IdPromocion,
                ISNULL(dv.NombrePromocion, N'') AS NombrePromocion,
                ISNULL(dv.TipoPromocion, N'') AS TipoPromocion,
                dv.ValorPromocion,
                CAST(dv.FinPromocion AS DATE) AS FinPromocion,
                ISNULL(cred.CreditedQuantity, 0) AS CreditedQuantity,
                ISNULL(cred.CreditedBaseQuantity, 0) AS CreditedBaseQuantity,
                ISNULL(cred.CreditedDiscountAmount, 0) AS CreditedDiscountAmount,
                ISNULL(cred.CreditedTaxAmount, 0) AS CreditedTaxAmount
            FROM dbo.T_DetalleVenta dv
            LEFT JOIN dbo.T_Productos p
                ON p.IdProducto = dv.IdProducto
               AND p.TenantId = dv.TenantId
            OUTER APPLY (
                SELECT
                    SUM(cd.Cantidad) AS CreditedQuantity,
                    SUM(ISNULL(cd.CantidadBase, cd.Cantidad)) AS CreditedBaseQuantity,
                    SUM(ISNULL(cd.Descuento, 0)) AS CreditedDiscountAmount,
                    SUM(ISNULL(cd.Impuesto, 0)) AS CreditedTaxAmount
                FROM dbo.T_NotaCreditoDetalle cd
                INNER JOIN dbo.T_NotaCredito cn
                    ON cn.IdNotaCredito = cd.IdNotaCredito
                   AND cn.TenantId = cd.TenantId
                WHERE cd.TenantId = dv.TenantId
                  AND cd.IdDetalleVenta = dv.IdDetalleVenta
                  AND ISNULL(cn.Estado, N'') <> N'ANULADA'
            ) cred
            WHERE dv.TenantId = @TenantId
              AND dv.IdTienda = @idTienda
              AND dv.IdVenta = @idVenta
            ORDER BY dv.IdDetalleVenta;
            """;

        var lineRows = await session.Connection.QueryAsync<SaleLineRow>(
            session.Command(linesSql, new { TenantId = tenantId, idTienda, idVenta }, cancellationToken));
        var lines = lineRows.Select(row => new CreditNoteSaleLineDto(
            row.IdDetalleVenta,
            row.IdProducto,
            row.Sku,
            row.Barcode,
            row.ProductName,
            row.Quantity,
            row.UnitOfMeasure,
            row.UnitPrice,
            row.DiscountAmount,
            row.TaxAmount,
            row.TaxName,
            row.Cost,
            row.Expiration.HasValue ? DateOnly.FromDateTime(row.Expiration.Value) : null,
            row.IsInventoryTracked,
            row.IdPresentacion,
            row.PresentationName,
            row.FactorBase,
            row.BaseQuantity,
            row.Lot,
            row.IdPromocion,
            row.NombrePromocion,
            row.TipoPromocion,
            row.ValorPromocion,
            row.FinPromocion.HasValue ? DateOnly.FromDateTime(row.FinPromocion.Value) : null,
            row.TipoProducto,
            row.CreditedQuantity,
            Math.Max(
                0m,
                decimal.Round(row.Quantity - row.CreditedQuantity, 4, MidpointRounding.AwayFromZero)),
            row.CreditedBaseQuantity,
            row.CreditedDiscountAmount,
            row.CreditedTaxAmount)).ToList();
        var total = decimal.Round(
            lines.Sum(line => line.Total),
            2,
            MidpointRounding.AwayFromZero);

        return new CreditNoteSaleDto(
            header.IdVenta,
            header.Number,
            header.CreationDate,
            header.ClientName,
            header.SellerName,
            header.Estado,
            total,
            lines,
            header.UserActionName,
            header.PaymentMethodId);
    }

    public async Task<bool> IsCashPaymentMethodAsync(
        int idMetodoPago,
        CancellationToken cancellationToken)
    {
        const string sql = """
            SELECT CAST(CASE WHEN EXISTS
            (
                SELECT 1
                FROM dbo.T_MetodoPago
                WHERE IdMetodoPago = @idMetodoPago
                  AND UPPER(LTRIM(RTRIM(ISNULL(Codigo, N'')))) = N'EF'
            ) THEN 1 ELSE 0 END AS BIT);
            """;

        return await session.Connection.QuerySingleAsync<bool>(
            session.Command(sql, new { idMetodoPago }, cancellationToken));
    }

    public async Task<int> CreateAsync(
        CreditNote creditNote,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            INSERT INTO dbo.T_NotaCredito
                (TenantId, IdTienda, Prefijo, Consecutivo, IdVenta, Motivo, Estado,
                 EstadoNotaCreditoDIAN, CreationDate, IdUserAction, IdAperturaCierreCaja, IdMetodoPago)
            VALUES
                (@TenantId, @IdTienda, @Prefijo, @Consecutivo, @IdVenta, @Motivo, @Estado,
                 @EstadoDIAN, @CreationDate, @IdUserAction, @IdAperturaCierreCaja, @IdMetodoPago);
            SELECT CAST(SCOPE_IDENTITY() AS INT);
            """;

        var idNotaCredito = await session.Connection.QuerySingleAsync<int>(
            session.Command(headerSql, new
            {
                creditNote.TenantId,
                creditNote.IdTienda,
                creditNote.Prefijo,
                creditNote.Consecutivo,
                creditNote.IdVenta,
                creditNote.Motivo,
                creditNote.Estado,
                creditNote.EstadoDIAN,
                creditNote.CreationDate,
                creditNote.IdUserAction,
                creditNote.IdAperturaCierreCaja,
                creditNote.IdMetodoPago
            }, cancellationToken));

        const string detailSql = """
            INSERT INTO dbo.T_NotaCreditoDetalle
                (TenantId, IdTienda, IdNotaCredito, IdDetalleVenta, IdProducto, Sku, CodigoBarras,
                 NombreProducto, Cantidad, CantidadBase, IdPresentacion, NombrePresentacion,
                 FactorPresentacion, UnidadMedida, PrecioUnitario, Descuento, NombreTributo,
                 Impuesto, FechaVencimiento, IdPromocion, NombrePromocion, TipoPromocion,
                 ValorPromocion, FinPromocion, CreationDate, IdUserAction)
            VALUES
                (@TenantId, @IdTienda, @IdNotaCredito, @IdDetalleVenta, @IdProducto, @Sku, @Barcode,
                 @ProductName, @Quantity, @BaseQuantity, @IdPresentacion, @PresentationName,
                 @FactorBase, @UnitOfMeasure, @UnitPrice, @DiscountAmount, @TaxName,
                 @TaxAmount, @Expiration, @IdPromocion, @NombrePromocion, @TipoPromocion,
                 @ValorPromocion, @FinPromocion, @CreationDate, @IdUserAction);
            """;

        foreach (var line in creditNote.Lines)
        {
            await session.Connection.ExecuteAsync(
                session.Command(detailSql, new
                {
                    creditNote.IdTienda,
                    IdNotaCredito = idNotaCredito,
                    line.IdDetalleVenta,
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
                    DiscountAmount = line.DiscountAmount,
                    TaxName = line.TaxName,
                    TaxAmount = line.TaxAmount,
                    Expiration = line.Expiration.HasValue
                        ? line.Expiration.Value.ToDateTime(TimeOnly.MinValue)
                        : (DateTime?)null,
                    line.IdPromocion,
                    NombrePromocion = line.NombrePromocion,
                    line.TipoPromocion,
                    line.ValorPromocion,
                    FinPromocion = line.FinPromocion,
                    creditNote.CreationDate,
                    creditNote.IdUserAction
                }, cancellationToken));
        }

        return idNotaCredito;
    }

    public async Task MarkSaleAnnuledAsync(
        int tenantId,
        int idTienda,
        int idVenta,
        int idUser,
        DateTime now,
        CancellationToken cancellationToken)
    {
        const string sql = """
            UPDATE dbo.T_Ventas
            SET Estado = N'ANULADA',
                IdUserActionNotaCredito = @idUser,
                UpdateDate = @now
            WHERE TenantId = @TenantId
              AND IdTienda = @idTienda
              AND IdVenta = @idVenta
              AND Estado <> N'ANULADA';
            """;

        var affected = await session.Connection.ExecuteAsync(
            session.Command(sql, new { TenantId = tenantId, idTienda, idVenta, idUser, now }, cancellationToken));
        if (affected != 1)
        {
            throw new InvalidOperationException("No se pudo anular la venta.");
        }
    }

    public async Task<IReadOnlyList<CreditNoteListItem>> ListAsync(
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
                nc.IdNotaCredito,
                CONCAT(ISNULL(nc.Prefijo, N''), CAST(nc.Consecutivo AS NVARCHAR(30))) AS Number,
                nc.IdVenta,
                CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) AS SaleNumber,
                nc.CreationDate,
                COALESCE(NULLIF(LTRIM(RTRIM(c.NombreRazonSocial)), N''), c.NumeroDocumento, N'-') AS ClientName,
                nc.Motivo,
                ISNULL(nc.Estado, N'') AS Estado,
                nc.EstadoNotaCreditoDIAN AS EstadoDIAN,
                COALESCE(NULLIF(LTRIM(RTRIM(u.UserName)), N''), N'-') AS UserName,
                ISNULL(tot.Total, 0) AS Total
            FROM dbo.T_NotaCredito nc
            LEFT JOIN dbo.T_Ventas v
                ON v.IdVenta = nc.IdVenta
               AND v.TenantId = nc.TenantId
            LEFT JOIN dbo.T_Cliente c
                ON c.IdCliente = v.IdCliente
               AND c.TenantId = v.TenantId
            LEFT JOIN dbo.T_User u
                ON u.IdUser = nc.IdUserAction
               AND u.TenantId = nc.TenantId
            OUTER APPLY (
                SELECT SUM(d.PrecioUnitario * d.Cantidad - ISNULL(d.Descuento, 0) + ISNULL(d.Impuesto, 0)) AS Total
                FROM dbo.T_NotaCreditoDetalle d
                WHERE d.IdNotaCredito = nc.IdNotaCredito
                  AND d.TenantId = nc.TenantId
            ) tot
            WHERE nc.TenantId = @TenantId
              AND nc.IdTienda = @idTienda
              AND (@idUser IS NULL OR nc.IdUserAction = @idUser)
              AND (@from IS NULL OR nc.CreationDate >= @from)
              AND (@to IS NULL OR nc.CreationDate < DATEADD(day, 1, @to))
              AND (
                    @term IS NULL
                    OR @term = N''
                    OR CONCAT(ISNULL(nc.Prefijo, N''), CAST(nc.Consecutivo AS NVARCHAR(30))) LIKE N'%' + @term + N'%'
                    OR CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) LIKE N'%' + @term + N'%'
                    OR ISNULL(c.NombreRazonSocial, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(c.NumeroDocumento, N'') LIKE N'%' + @term + N'%'
                    OR ISNULL(nc.Motivo, N'') LIKE N'%' + @term + N'%'
                    OR EXISTS (
                        SELECT 1
                        FROM dbo.T_NotaCreditoDetalle df
                        WHERE df.TenantId = nc.TenantId
                          AND df.IdNotaCredito = nc.IdNotaCredito
                          AND (
                                ISNULL(df.CodigoBarras, N'') LIKE N'%' + @term + N'%'
                                OR ISNULL(df.Sku, N'') LIKE N'%' + @term + N'%'
                                OR ISNULL(df.NombreProducto, N'') LIKE N'%' + @term + N'%'
                          )
                    )
              )
            ORDER BY nc.CreationDate DESC, nc.IdNotaCredito DESC;
            """;

        var rows = await session.Connection.QueryAsync<CreditNoteListItem>(
            session.Command(sql, new { TenantId = tenantId, idTienda, idUser, term, from, to, take }, cancellationToken));
        return rows.ToList();
    }

    public async Task<CreditNoteDetailDto?> GetByIdAsync(
        int tenantId,
        int idTienda,
        int idNotaCredito,
        int? idUser,
        CancellationToken cancellationToken)
    {
        const string headerSql = """
            SELECT
                nc.IdNotaCredito,
                CONCAT(ISNULL(nc.Prefijo, N''), CAST(nc.Consecutivo AS NVARCHAR(30))) AS Number,
                nc.IdVenta,
                CONCAT(ISNULL(v.Prefijo, N''), CAST(v.Consecutivo AS NVARCHAR(30))) AS SaleNumber,
                nc.CreationDate,
                COALESCE(NULLIF(LTRIM(RTRIM(c.NombreRazonSocial)), N''), c.NumeroDocumento, N'-') AS ClientName,
                nc.Motivo,
                ISNULL(nc.Estado, N'') AS Estado,
                nc.EstadoNotaCreditoDIAN AS EstadoDIAN,
                COALESCE(NULLIF(LTRIM(RTRIM(u.UserName)), N''), N'-') AS UserName
            FROM dbo.T_NotaCredito nc
            LEFT JOIN dbo.T_Ventas v
                ON v.IdVenta = nc.IdVenta
               AND v.TenantId = nc.TenantId
            LEFT JOIN dbo.T_Cliente c
                ON c.IdCliente = v.IdCliente
               AND c.TenantId = v.TenantId
            LEFT JOIN dbo.T_User u
                ON u.IdUser = nc.IdUserAction
               AND u.TenantId = nc.TenantId
            WHERE nc.TenantId = @TenantId
              AND nc.IdTienda = @idTienda
              AND nc.IdNotaCredito = @idNotaCredito
              AND (@idUser IS NULL OR nc.IdUserAction = @idUser);
            """;

        var header = await session.Connection.QuerySingleOrDefaultAsync<CreditNoteHeaderRow>(
            session.Command(headerSql, new { TenantId = tenantId, idTienda, idNotaCredito, idUser }, cancellationToken));
        if (header is null)
        {
            return null;
        }

        const string linesSql = """
            SELECT
                d.IdDetalleVenta,
                d.IdProducto,
                ISNULL(d.Sku, N'') AS Sku,
                ISNULL(d.CodigoBarras, N'') AS Barcode,
                ISNULL(d.NombreProducto, N'') AS ProductName,
                d.Cantidad AS Quantity,
                ISNULL(d.CantidadBase, d.Cantidad) AS BaseQuantity,
                d.IdPresentacion,
                ISNULL(d.NombrePresentacion, N'') AS PresentationName,
                ISNULL(d.FactorPresentacion, 1) AS FactorBase,
                ISNULL(d.UnidadMedida, N'') AS UnitOfMeasure,
                d.PrecioUnitario AS UnitPrice,
                ISNULL(d.Descuento, 0) AS DiscountAmount,
                ISNULL(d.Impuesto, 0) AS TaxAmount,
                ISNULL(d.NombreTributo, N'') AS TaxName,
                CAST(d.FechaVencimiento AS DATE) AS Expiration,
                ISNULL(NULLIF(LTRIM(RTRIM(dv.CodigoLote)), N''), N'') AS Lot,
                d.IdPromocion,
                ISNULL(d.NombrePromocion, N'') AS NombrePromocion,
                ISNULL(d.TipoPromocion, N'') AS TipoPromocion,
                d.ValorPromocion,
                CAST(d.FinPromocion AS DATE) AS FinPromocion
            FROM dbo.T_NotaCreditoDetalle d
            LEFT JOIN dbo.T_DetalleVenta dv
                ON dv.TenantId = d.TenantId
               AND dv.IdDetalleVenta = d.IdDetalleVenta
            WHERE d.TenantId = @TenantId
              AND d.IdNotaCredito = @idNotaCredito
            ORDER BY d.IdNotaCreditoDetalle;
            """;

        var lineRows = await session.Connection.QueryAsync<CreditNoteDetailLineRow>(
            session.Command(linesSql, new { TenantId = tenantId, idNotaCredito }, cancellationToken));
        var lines = lineRows.Select(row => new CreditNoteDetailLineDto(
            row.IdDetalleVenta,
            row.IdProducto,
            row.Sku,
            row.Barcode,
            row.ProductName,
            row.Quantity,
            row.UnitOfMeasure,
            row.UnitPrice,
            row.DiscountAmount,
            row.TaxAmount,
            row.TaxName,
            row.Expiration.HasValue ? DateOnly.FromDateTime(row.Expiration.Value) : null,
            decimal.Round(
                row.UnitPrice * row.Quantity - row.DiscountAmount + row.TaxAmount,
                2,
                MidpointRounding.AwayFromZero),
            row.PresentationName,
            row.FactorBase,
            row.BaseQuantity,
            row.Lot,
            row.IdPromocion,
            row.NombrePromocion,
            row.TipoPromocion,
            row.ValorPromocion,
            row.FinPromocion.HasValue ? DateOnly.FromDateTime(row.FinPromocion.Value) : null)).ToList();
        var total = decimal.Round(
            lines.Sum(line => line.Total),
            2,
            MidpointRounding.AwayFromZero);

        return new CreditNoteDetailDto(
            header.IdNotaCredito,
            header.Number,
            header.IdVenta,
            header.SaleNumber,
            header.CreationDate,
            header.ClientName,
            header.Motivo,
            header.Estado,
            header.EstadoDIAN,
            header.UserName,
            total,
            lines);
    }

    private sealed record SaleHeaderRow(
        int IdVenta,
        string Number,
        DateTime CreationDate,
        string ClientName,
        string SellerName,
        string Estado,
        int? PaymentMethodId,
        string UserActionName);

    private sealed record SaleLineRow(
        int IdDetalleVenta,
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
        decimal DiscountAmount,
        decimal TaxAmount,
        string TaxName,
        decimal Cost,
        DateTime? Expiration,
        bool IsInventoryTracked,
        string TipoProducto,
        string Lot,
        int? IdPromocion,
        string NombrePromocion,
        string TipoPromocion,
        decimal? ValorPromocion,
        DateTime? FinPromocion,
        decimal CreditedQuantity,
        decimal CreditedBaseQuantity,
        decimal CreditedDiscountAmount,
        decimal CreditedTaxAmount);

    private sealed record CreditNoteHeaderRow(
        int IdNotaCredito,
        string Number,
        int IdVenta,
        string SaleNumber,
        DateTime CreationDate,
        string ClientName,
        string? Motivo,
        string Estado,
        string? EstadoDIAN,
        string UserName);

    private sealed record CreditNoteDetailLineRow(
        int IdDetalleVenta,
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
