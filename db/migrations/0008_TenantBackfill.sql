SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
DECLARE @Tables TABLE (TableName sysname NOT NULL PRIMARY KEY);
INSERT INTO @Tables (TableName)
VALUES
    (N'T_AuditLog'), (N'T_AperturaCierreCaja'), (N'T_Categorias'), (N'T_Cliente'),
    (N'T_CodigosBarras'), (N'T_ConversionesProducto'), (N'T_Cotizacion'), (N'T_CredencialesApi'),
    (N'T_DetalleCotizacion'), (N'T_DetalleEntradasInventario'), (N'T_DetalleSalidasInventario'),
    (N'T_DetalleVenta'), (N'T_DetalleVenta_Suspendidas'), (N'T_EntradasInventario'), (N'T_Gastos'),
    (N'T_InvoiceOutbox'), (N'T_ListasPrecios'), (N'T_Marcas'), (N'T_NotaCredito'),
    (N'T_NotaCreditoDetalle'), (N'T_Pagos'), (N'T_PagosVenta'), (N'T_PagosVenta_Suspendidas'),
    (N'T_Parametros'), (N'T_PreciosCliente'), (N'T_PreciosProducto'), (N'T_Producto_grupo_detalle'),
    (N'T_Productos'), (N'T_Promociones'), (N'T_PromocionesProductos'), (N'T_Proveedores'),
    (N'T_RangoNumeracion'), (N'T_Role'), (N'T_SalidasInventario'), (N'T_StockActual'), (N'T_Tienda'),
    (N'T_TipoCliente'), (N'T_User'), (N'T_Vendedor'), (N'T_Ventas'), (N'T_Ventas_Suspendidas'),
    (N'TR_User_Menu');

DECLARE @TableName sysname;
DECLARE @Sql NVARCHAR(MAX);

WHILE EXISTS (SELECT 1 FROM @Tables)
BEGIN
    SELECT TOP (1) @TableName = TableName FROM @Tables ORDER BY TableName;

    SET @Sql = N'UPDATE dbo.' + QUOTENAME(@TableName)
        + N' SET TenantId = 1 WHERE TenantId IS NULL;';
    EXEC sp_executesql @Sql;

    IF COL_LENGTH(N'dbo.' + @TableName, N'IdTienda') IS NOT NULL
    BEGIN
        SET @Sql = N'UPDATE dbo.' + QUOTENAME(@TableName)
            + N' SET TenantId = IdTienda WHERE IdTienda IS NOT NULL;';
        EXEC sp_executesql @Sql;
    END

    DELETE FROM @Tables WHERE TableName = @TableName;
END;

UPDATE dbo.T_User SET IdTienda = 1 WHERE IdTienda IS NULL;
GO
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_DetalleVenta d
INNER JOIN dbo.T_Ventas p ON p.IdVenta = d.IdVenta;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_PagosVenta d
INNER JOIN dbo.T_Ventas p ON p.IdVenta = d.IdVenta;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_NotaCredito d
INNER JOIN dbo.T_Ventas p ON p.IdVenta = d.IdVenta;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_NotaCreditoDetalle d
INNER JOIN dbo.T_NotaCredito p ON p.IdNotaCredito = d.IdNotaCredito;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_DetalleCotizacion d
INNER JOIN dbo.T_Cotizacion p ON p.IdCotizacion = d.IdCotizacion;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_DetalleVenta_Suspendidas d
INNER JOIN dbo.T_Ventas_Suspendidas p ON p.IdVenta_Suspendidas = d.IdVenta_Suspendidas;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_PagosVenta_Suspendidas d
INNER JOIN dbo.T_Ventas_Suspendidas p ON p.IdVenta_Suspendidas = d.IdVenta_Suspendidas;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_DetalleEntradasInventario d
INNER JOIN dbo.T_EntradasInventario p ON p.IdEntradasInventario = d.IdEntradasInventario;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_DetalleSalidasInventario d
INNER JOIN dbo.T_SalidasInventario p ON p.IdSalidasInventario = d.IdSalidasInventario;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_CodigosBarras d
INNER JOIN dbo.T_Productos p ON p.IdProducto = d.IdProducto;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_PreciosProducto d
INNER JOIN dbo.T_Productos p ON p.IdProducto = d.IdProducto;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_PreciosCliente d
INNER JOIN dbo.T_Productos p ON p.IdProducto = d.IdProducto;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_PromocionesProductos d
INNER JOIN dbo.T_Promociones p ON p.IdPromocion = d.IdPromocion;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_ConversionesProducto d
INNER JOIN dbo.T_Productos p ON p.IdProducto = d.IdProductoPadre;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_Producto_grupo_detalle d
INNER JOIN dbo.T_Productos p ON p.IdProducto = d.IdProductoIndividual;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.TR_User_Menu d
INNER JOIN dbo.T_User p ON p.IdUser = d.IdUser;
UPDATE d
SET d.TenantId = p.TenantId
FROM dbo.T_AuditLog d
INNER JOIN dbo.T_User p ON p.IdUser = d.IdUserAction;
GO
SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
DECLARE @Tables TABLE (TableName sysname NOT NULL PRIMARY KEY);
INSERT INTO @Tables (TableName)
VALUES
    (N'T_AuditLog'), (N'T_AperturaCierreCaja'), (N'T_Categorias'), (N'T_Cliente'),
    (N'T_CodigosBarras'), (N'T_ConversionesProducto'), (N'T_Cotizacion'), (N'T_CredencialesApi'),
    (N'T_DetalleCotizacion'), (N'T_DetalleEntradasInventario'), (N'T_DetalleSalidasInventario'),
    (N'T_DetalleVenta'), (N'T_DetalleVenta_Suspendidas'), (N'T_EntradasInventario'), (N'T_Gastos'),
    (N'T_InvoiceOutbox'), (N'T_ListasPrecios'), (N'T_Marcas'), (N'T_NotaCredito'),
    (N'T_NotaCreditoDetalle'), (N'T_Pagos'), (N'T_PagosVenta'), (N'T_PagosVenta_Suspendidas'),
    (N'T_Parametros'), (N'T_PreciosCliente'), (N'T_PreciosProducto'), (N'T_Producto_grupo_detalle'),
    (N'T_Productos'), (N'T_Promociones'), (N'T_PromocionesProductos'), (N'T_Proveedores'),
    (N'T_RangoNumeracion'), (N'T_Role'), (N'T_SalidasInventario'), (N'T_StockActual'), (N'T_Tienda'),
    (N'T_TipoCliente'), (N'T_User'), (N'T_Vendedor'), (N'T_Ventas'), (N'T_Ventas_Suspendidas'),
    (N'TR_User_Menu');

DECLARE @TableName sysname;
DECLARE @Sql NVARCHAR(MAX);

WHILE EXISTS (SELECT 1 FROM @Tables)
BEGIN
    SELECT TOP (1) @TableName = TableName FROM @Tables ORDER BY TableName;

    SET @Sql = N'IF EXISTS (SELECT 1 FROM dbo.' + QUOTENAME(@TableName)
        + N' WHERE TenantId IS NULL) RAISERROR(N''TenantId pendiente.'', 16, 1);';
    EXEC sp_executesql @Sql;

    DELETE FROM @Tables WHERE TableName = @TableName;
END;
GO
