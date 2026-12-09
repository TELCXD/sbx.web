SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
DECLARE @Targets TABLE
(
    Id INT IDENTITY(1, 1) NOT NULL PRIMARY KEY,
    TableName sysname NOT NULL,
    ColumnsCsv NVARCHAR(400) NOT NULL
);

INSERT INTO @Targets (TableName, ColumnsCsv)
VALUES
    (N'T_Categorias', N'Nombre'), (N'T_Marcas', N'Nombre'), (N'T_TipoCliente', N'Nombre'),
    (N'T_Role', N'NameRole'), (N'T_ListasPrecios', N'NombreLista'), (N'T_Promociones', N'NombrePromocion'),
    (N'T_Proveedores', N'NumeroDocumento'), (N'T_Proveedores', N'NombreRazonSocial'),
    (N'T_Proveedores', N'Telefono'), (N'T_Proveedores', N'Email'),
    (N'T_Cliente', N'NumeroDocumento'), (N'T_Cliente', N'Telefono'), (N'T_Cliente', N'Email'),
    (N'T_Vendedor', N'NumeroDocumento'), (N'T_Vendedor', N'Telefono'),
    (N'T_CodigosBarras', N'CodigoBarra'), (N'T_Productos', N'Sku'), (N'T_Productos', N'CodigoBarras'),
    (N'T_Tienda', N'CorreoDistribucion'), (N'T_Tienda', N'NombreRazonSocial'),
    (N'T_Tienda', N'Telefono'), (N'T_Tienda', N'NumeroDocumento'),
    (N'T_InvoiceOutbox', N'RequestId'),
    (N'T_RangoNumeracion', N'IdTienda,Id_TipoDocumentoRangoNumeracion,Prefijo'),
    (N'T_Ventas', N'IdTienda,Prefijo,Consecutivo'),
    (N'T_NotaCredito', N'IdTienda,Prefijo,Consecutivo');

DECLARE @Id INT = 1;
DECLARE @TableName sysname;
DECLARE @ColumnsCsv NVARCHAR(400);
DECLARE @IndexName sysname;
DECLARE @Sql NVARCHAR(MAX);

WHILE @Id <= (SELECT MAX(Id) FROM @Targets)
BEGIN
    SELECT @TableName = TableName, @ColumnsCsv = ColumnsCsv FROM @Targets WHERE Id = @Id;

    SELECT @IndexName = i.name
    FROM sys.indexes i
    WHERE i.object_id = OBJECT_ID(N'dbo.' + @TableName)
      AND i.is_unique = 1
      AND i.name IS NOT NULL
      AND STUFF((
          SELECT N',' + c.name
          FROM sys.index_columns ic
          INNER JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
          WHERE ic.object_id = i.object_id AND ic.index_id = i.index_id
          ORDER BY ic.key_ordinal
          FOR XML PATH('')), 1, 1, N'') = @ColumnsCsv;

    IF @IndexName IS NOT NULL
    BEGIN
        IF EXISTS (
            SELECT 1 FROM sys.indexes
            WHERE object_id = OBJECT_ID(N'dbo.' + @TableName)
              AND name = @IndexName
              AND is_unique_constraint = 1)
        BEGIN
            SET @Sql = N'ALTER TABLE dbo.' + QUOTENAME(@TableName)
                + N' DROP CONSTRAINT ' + QUOTENAME(@IndexName) + N';';
        END
        ELSE
        BEGIN
            SET @Sql = N'DROP INDEX ' + QUOTENAME(@IndexName)
                + N' ON dbo.' + QUOTENAME(@TableName) + N';';
        END

        EXEC sp_executesql @Sql;
    END

    SET @Id = @Id + 1;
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

    SET @Sql = N'ALTER TABLE dbo.' + QUOTENAME(@TableName)
        + N' ALTER COLUMN TenantId INT NOT NULL;';
    EXEC sp_executesql @Sql;

    IF NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys
        WHERE name = N'FK_' + @TableName + N'_T_Tenant'
    )
    BEGIN
        SET @Sql = N'ALTER TABLE dbo.' + QUOTENAME(@TableName)
            + N' WITH CHECK ADD CONSTRAINT ' + QUOTENAME(N'FK_' + @TableName + N'_T_Tenant')
            + N' FOREIGN KEY (TenantId) REFERENCES dbo.T_Tenant(TenantId);';
        EXEC sp_executesql @Sql;
    END

    DELETE FROM @Tables WHERE TableName = @TableName;
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_Tienda')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Tienda ON dbo.T_Tienda(TenantId, IdTienda);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_User')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_User ON dbo.T_User(TenantId, IdUser);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_Productos')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Productos ON dbo.T_Productos(TenantId, IdProducto);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_Cliente')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Cliente ON dbo.T_Cliente(TenantId, IdCliente);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_Vendedor')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Vendedor ON dbo.T_Vendedor(TenantId, IdVendedor);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_ListasPrecios')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_ListasPrecios ON dbo.T_ListasPrecios(TenantId, IdListaPrecio);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_Promociones')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Promociones ON dbo.T_Promociones(TenantId, IdPromocion);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_Ventas')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Ventas ON dbo.T_Ventas(TenantId, IdVenta);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_Ventas_Suspendidas')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Ventas_Suspendidas ON dbo.T_Ventas_Suspendidas(TenantId, IdVenta_Suspendidas);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_EntradasInventario')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_EntradasInventario ON dbo.T_EntradasInventario(TenantId, IdEntradasInventario);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_SalidasInventario')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_SalidasInventario ON dbo.T_SalidasInventario(TenantId, IdSalidasInventario);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_NotaCredito')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_NotaCredito ON dbo.T_NotaCredito(TenantId, IdNotaCredito);
IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = N'UIX_Tenant_T_Cotizacion')
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Cotizacion ON dbo.T_Cotizacion(TenantId, IdCotizacion);
GO
DECLARE @Indexes TABLE (IndexName sysname NOT NULL PRIMARY KEY, SqlStatement NVARCHAR(MAX) NOT NULL);
INSERT INTO @Indexes (IndexName, SqlStatement)
VALUES
    (N'UIX_Tenant_T_Categorias_Nombre', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Categorias_Nombre ON dbo.T_Categorias(TenantId, Nombre);'),
    (N'UIX_Tenant_T_Marcas_Nombre', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Marcas_Nombre ON dbo.T_Marcas(TenantId, Nombre);'),
    (N'UIX_Tenant_T_TipoCliente_Nombre', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_TipoCliente_Nombre ON dbo.T_TipoCliente(TenantId, Nombre);'),
    (N'UIX_Tenant_T_Role_Nombre', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Role_Nombre ON dbo.T_Role(TenantId, NameRole);'),
    (N'UIX_Tenant_T_ListasPrecios_Nombre', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_ListasPrecios_Nombre ON dbo.T_ListasPrecios(TenantId, NombreLista);'),
    (N'UIX_Tenant_T_Promociones_Nombre', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Promociones_Nombre ON dbo.T_Promociones(TenantId, NombrePromocion);'),
    (N'UIX_Tenant_T_Proveedores_Documento', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Proveedores_Documento ON dbo.T_Proveedores(TenantId, NumeroDocumento);'),
    (N'UIX_Tenant_T_Proveedores_RazonSocial', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Proveedores_RazonSocial ON dbo.T_Proveedores(TenantId, NombreRazonSocial);'),
    (N'UIX_Tenant_T_Proveedores_Telefono', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Proveedores_Telefono ON dbo.T_Proveedores(TenantId, Telefono);'),
    (N'UIX_Tenant_T_Proveedores_Email', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Proveedores_Email ON dbo.T_Proveedores(TenantId, Email) WHERE Email IS NOT NULL;'),
    (N'UIX_Tenant_T_Cliente_Documento', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Cliente_Documento ON dbo.T_Cliente(TenantId, NumeroDocumento);'),
    (N'UIX_Tenant_T_Cliente_Telefono', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Cliente_Telefono ON dbo.T_Cliente(TenantId, Telefono);'),
    (N'UIX_Tenant_T_Cliente_Email', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Cliente_Email ON dbo.T_Cliente(TenantId, Email) WHERE Email IS NOT NULL;'),
    (N'UIX_Tenant_T_Vendedor_Documento', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Vendedor_Documento ON dbo.T_Vendedor(TenantId, NumeroDocumento);'),
    (N'UIX_Tenant_T_Vendedor_Telefono', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Vendedor_Telefono ON dbo.T_Vendedor(TenantId, Telefono);'),
    (N'UIX_Tenant_T_CodigosBarras_Codigo', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_CodigosBarras_Codigo ON dbo.T_CodigosBarras(TenantId, CodigoBarra);'),
    (N'UIX_Tenant_T_Productos_Sku', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Productos_Sku ON dbo.T_Productos(TenantId, Sku) WHERE Sku IS NOT NULL AND Activo = 1;'),
    (N'UIX_Tenant_T_Productos_CodigoBarras', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Productos_CodigoBarras ON dbo.T_Productos(TenantId, CodigoBarras) WHERE CodigoBarras IS NOT NULL AND Activo = 1;'),
    (N'UIX_Tenant_T_Tienda_Correo', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Tienda_Correo ON dbo.T_Tienda(TenantId, CorreoDistribucion);'),
    (N'UIX_Tenant_T_Tienda_RazonSocial', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Tienda_RazonSocial ON dbo.T_Tienda(TenantId, NombreRazonSocial);'),
    (N'UIX_Tenant_T_Tienda_Telefono', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Tienda_Telefono ON dbo.T_Tienda(TenantId, Telefono);'),
    (N'UIX_Tenant_T_Tienda_Documento', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Tienda_Documento ON dbo.T_Tienda(TenantId, NumeroDocumento);'),
    (N'UIX_Tenant_T_InvoiceOutbox_RequestId', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_InvoiceOutbox_RequestId ON dbo.T_InvoiceOutbox(TenantId, RequestId);'),
    (N'UIX_Tenant_T_RangoNumeracion_Prefijo', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_RangoNumeracion_Prefijo ON dbo.T_RangoNumeracion(TenantId, IdTienda, Id_TipoDocumentoRangoNumeracion, Prefijo);'),
    (N'UIX_Tenant_T_Ventas_Consecutivo', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Ventas_Consecutivo ON dbo.T_Ventas(TenantId, IdTienda, Prefijo, Consecutivo) WHERE Estado <> N''ANULADA'';'),
    (N'UIX_Tenant_T_NotaCredito_Consecutivo', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_NotaCredito_Consecutivo ON dbo.T_NotaCredito(TenantId, IdTienda, Prefijo, Consecutivo);'),
    (N'UIX_Tenant_T_StockActual_Lote', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_StockActual_Lote ON dbo.T_StockActual(TenantId, IdTienda, IdProducto, CodigoLote);'),
    (N'UIX_Tenant_T_PreciosProducto', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_PreciosProducto ON dbo.T_PreciosProducto(TenantId, IdListaPrecio, IdProducto);'),
    (N'UIX_Tenant_T_PreciosCliente', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_PreciosCliente ON dbo.T_PreciosCliente(TenantId, IdCliente, IdProducto);'),
    (N'UIX_Tenant_T_ConversionesProducto', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_ConversionesProducto ON dbo.T_ConversionesProducto(TenantId, IdProductoPadre, IdProductoHijo);'),
    (N'UIX_Tenant_T_ProductoGrupoDetalle', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_ProductoGrupoDetalle ON dbo.T_Producto_grupo_detalle(TenantId, IdProductoGrupo, IdProductoIndividual);'),
    (N'UIX_Tenant_T_PromocionesProductos', N'CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_PromocionesProductos ON dbo.T_PromocionesProductos(TenantId, IdPromocion, IdProducto);');

DECLARE @IndexName sysname;
DECLARE @Statement NVARCHAR(MAX);

WHILE EXISTS (SELECT 1 FROM @Indexes)
BEGIN
    SELECT TOP (1) @IndexName = IndexName, @Statement = SqlStatement FROM @Indexes ORDER BY IndexName;

    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE name = @IndexName)
        EXEC sp_executesql @Statement;

    DELETE FROM @Indexes WHERE IndexName = @IndexName;
END;
GO
DECLARE @Fks TABLE
(
    Id INT IDENTITY(1, 1) NOT NULL PRIMARY KEY,
    ChildTable sysname NOT NULL,
    ParentTable sysname NOT NULL,
    ChildColumn sysname NOT NULL,
    ParentColumn sysname NOT NULL
);

INSERT INTO @Fks (ChildTable, ParentTable, ChildColumn, ParentColumn)
VALUES
    (N'T_DetalleVenta', N'T_Ventas', N'IdVenta', N'IdVenta'),
    (N'T_PagosVenta', N'T_Ventas', N'IdVenta', N'IdVenta'),
    (N'T_NotaCredito', N'T_Ventas', N'IdVenta', N'IdVenta'),
    (N'T_NotaCreditoDetalle', N'T_NotaCredito', N'IdNotaCredito', N'IdNotaCredito'),
    (N'T_DetalleCotizacion', N'T_Cotizacion', N'IdCotizacion', N'IdCotizacion'),
    (N'T_DetalleVenta_Suspendidas', N'T_Ventas_Suspendidas', N'IdVenta_Suspendidas', N'IdVenta_Suspendidas'),
    (N'T_PagosVenta_Suspendidas', N'T_Ventas_Suspendidas', N'IdVenta_Suspendidas', N'IdVenta_Suspendidas'),
    (N'T_DetalleEntradasInventario', N'T_EntradasInventario', N'IdEntradasInventario', N'IdEntradasInventario'),
    (N'T_DetalleSalidasInventario', N'T_SalidasInventario', N'IdSalidasInventario', N'IdSalidasInventario'),
    (N'T_StockActual', N'T_Productos', N'IdProducto', N'IdProducto'),
    (N'T_CodigosBarras', N'T_Productos', N'IdProducto', N'IdProducto'),
    (N'T_PreciosProducto', N'T_Productos', N'IdProducto', N'IdProducto'),
    (N'T_PreciosProducto', N'T_ListasPrecios', N'IdListaPrecio', N'IdListaPrecio'),
    (N'T_PreciosCliente', N'T_Productos', N'IdProducto', N'IdProducto'),
    (N'T_PreciosCliente', N'T_Cliente', N'IdCliente', N'IdCliente'),
    (N'T_PromocionesProductos', N'T_Promociones', N'IdPromocion', N'IdPromocion'),
    (N'T_PromocionesProductos', N'T_Productos', N'IdProducto', N'IdProducto'),
    (N'T_ConversionesProducto', N'T_Productos', N'IdProductoPadre', N'IdProducto'),
    (N'T_ConversionesProducto', N'T_Productos', N'IdProductoHijo', N'IdProducto'),
    (N'T_Producto_grupo_detalle', N'T_Productos', N'IdProductoGrupo', N'IdProducto'),
    (N'T_Producto_grupo_detalle', N'T_Productos', N'IdProductoIndividual', N'IdProducto'),
    (N'TR_User_Menu', N'T_User', N'IdUser', N'IdUser'),
    (N'T_AuditLog', N'T_User', N'IdUserAction', N'IdUser'),
    (N'T_Role', N'T_User', N'IdUserAction', N'IdUser'),
    (N'T_Ventas', N'T_Cliente', N'IdCliente', N'IdCliente'),
    (N'T_Ventas', N'T_Vendedor', N'IdVendedor', N'IdVendedor');

DECLARE @Id INT = 1;
DECLARE @ChildTable sysname;
DECLARE @ParentTable sysname;
DECLARE @ChildColumn sysname;
DECLARE @ParentColumn sysname;
DECLARE @ConstraintName sysname;
DECLARE @Sql NVARCHAR(MAX);

WHILE @Id <= (SELECT MAX(Id) FROM @Fks)
BEGIN
    SELECT
        @ChildTable = ChildTable,
        @ParentTable = ParentTable,
        @ChildColumn = ChildColumn,
        @ParentColumn = ParentColumn
    FROM @Fks
    WHERE Id = @Id;

    SET @Sql = N'';
    SELECT @Sql = @Sql + N'ALTER TABLE dbo.' + QUOTENAME(child.name)
        + N' DROP CONSTRAINT ' + QUOTENAME(fk.name) + N';'
    FROM sys.foreign_keys fk
    INNER JOIN sys.tables child ON child.object_id = fk.parent_object_id
    INNER JOIN sys.tables parent ON parent.object_id = fk.referenced_object_id
    WHERE child.name = @ChildTable AND parent.name = @ParentTable;

    IF LEN(@Sql) > 0
        EXEC sp_executesql @Sql;

    SET @ConstraintName = N'FK_Tenant_' + @ChildTable + N'_' + @ParentTable + N'_' + @ChildColumn;
    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = @ConstraintName)
    BEGIN
        SET @Sql = N'ALTER TABLE dbo.' + QUOTENAME(@ChildTable)
            + N' WITH CHECK ADD CONSTRAINT ' + QUOTENAME(@ConstraintName)
            + N' FOREIGN KEY (TenantId, ' + QUOTENAME(@ChildColumn) + N')'
            + N' REFERENCES dbo.' + QUOTENAME(@ParentTable)
            + N'(TenantId, ' + QUOTENAME(@ParentColumn) + N');';
        EXEC sp_executesql @Sql;
    END

    SET @Id = @Id + 1;
END;
GO
