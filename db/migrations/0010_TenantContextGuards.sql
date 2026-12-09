SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID(N'dbo.fn_SbxCurrentTenantId', N'FN') IS NOT NULL
    DROP FUNCTION dbo.fn_SbxCurrentTenantId;
GO
CREATE FUNCTION dbo.fn_SbxCurrentTenantId()
RETURNS INT
AS
BEGIN
    DECLARE @Context VARBINARY(128);
    SELECT @Context = CONTEXT_INFO();

    IF @Context IS NULL OR DATALENGTH(@Context) < 4
        RETURN NULL;

    RETURN CAST(SUBSTRING(@Context, 1, 4) AS INT);
END;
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
DECLARE @TriggerName sysname;
DECLARE @Sql NVARCHAR(MAX);

WHILE EXISTS (SELECT 1 FROM @Tables)
BEGIN
    SELECT TOP (1) @TableName = TableName FROM @Tables ORDER BY TableName;
    SET @TriggerName = N'TRG_Tenant_' + @TableName;

    SET @Sql = N'IF OBJECT_ID(N''dbo.' + @TriggerName + N''', N''TR'') IS NOT NULL'
        + N' DROP TRIGGER dbo.' + QUOTENAME(@TriggerName) + N';';
    EXEC sp_executesql @Sql;

    SET @Sql = N'CREATE TRIGGER dbo.' + QUOTENAME(@TriggerName)
        + N' ON dbo.' + QUOTENAME(@TableName)
        + N' AFTER INSERT, UPDATE'
        + N' AS'
        + N' BEGIN'
        + N' SET NOCOUNT ON;'
        + N' DECLARE @Ctx INT = dbo.fn_SbxCurrentTenantId();'
        + N' IF @Ctx IS NULL RETURN;'
        + N' IF EXISTS (SELECT 1 FROM inserted WHERE TenantId IS NULL OR TenantId <> @Ctx)'
        + N' BEGIN'
        + N' RAISERROR(N''Tenant inválido para %s.'', 16, 1, N''' + @TableName + N''');'
        + N' ROLLBACK TRANSACTION;'
        + N' RETURN;'
        + N' END'
        + N' END;';
    EXEC sp_executesql @Sql;

    DELETE FROM @Tables WHERE TableName = @TableName;
END;
GO
