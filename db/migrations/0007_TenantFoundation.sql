SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
IF OBJECT_ID(N'dbo.T_Tenant', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_Tenant
    (
        TenantId INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_T_Tenant PRIMARY KEY CLUSTERED,
        Nombre NVARCHAR(100) NOT NULL,
        Activo BIT NOT NULL CONSTRAINT DF_T_Tenant_Activo DEFAULT (1),
        CreationDate DATETIME2 NOT NULL CONSTRAINT DF_T_Tenant_CreationDate DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT UQ_T_Tenant_Nombre UNIQUE (Nombre)
    );

    INSERT INTO dbo.T_Tenant (Nombre)
    VALUES (N'Principal');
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
DECLARE @Sql NVARCHAR(MAX);

WHILE EXISTS (SELECT 1 FROM @Tables)
BEGIN
    SELECT TOP (1) @TableName = TableName FROM @Tables ORDER BY TableName;

    IF COL_LENGTH(N'dbo.' + @TableName, N'TenantId') IS NULL
    BEGIN
        SET @Sql = N'ALTER TABLE dbo.' + QUOTENAME(@TableName)
            + N' ADD TenantId INT NULL CONSTRAINT ' + QUOTENAME(N'DF_' + @TableName + N'_TenantId') + N' DEFAULT (1);';
        EXEC sp_executesql @Sql;
    END

    DELETE FROM @Tables WHERE TableName = @TableName;
END;

IF COL_LENGTH(N'dbo.T_User', N'IdTienda') IS NULL
BEGIN
    ALTER TABLE dbo.T_User
    ADD IdTienda INT NULL CONSTRAINT DF_T_User_IdTienda DEFAULT (1);
END;
GO
IF NOT EXISTS (
    SELECT 1
    FROM sys.foreign_keys
    WHERE name = N'FK_T_User_T_Tienda'
)
BEGIN
    ALTER TABLE dbo.T_User WITH CHECK
    ADD CONSTRAINT FK_T_User_T_Tienda
        FOREIGN KEY (IdTienda) REFERENCES dbo.T_Tienda(IdTienda);
END;
GO
