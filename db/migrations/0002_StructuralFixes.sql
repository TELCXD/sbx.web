IF NOT EXISTS (SELECT 1 FROM dbo.T_Tienda WHERE IdTienda = 1)
BEGIN
    INSERT INTO dbo.T_Tienda (IdTienda, NombreRazonSocial, CreationDate, IdUserAction)
    VALUES (1, N'Tienda Principal', SYSUTCDATETIME(), 1);
END
GO

DECLARE @Tables TABLE (TableName sysname NOT NULL);
INSERT INTO @Tables (TableName) VALUES
('T_Ventas'), ('T_DetalleVenta'), ('T_PagosVenta'),
('T_Ventas_Suspendidas'), ('T_DetalleVenta_Suspendidas'), ('T_PagosVenta_Suspendidas'),
('T_Cotizacion'), ('T_DetalleCotizacion'),
('T_EntradasInventario'), ('T_DetalleEntradasInventario'),
('T_SalidasInventario'), ('T_DetalleSalidasInventario'),
('T_AperturaCierreCaja'), ('T_RangoNumeracion'),
('T_NotaCredito'), ('T_NotaCreditoDetalle'), ('T_Gastos'), ('T_Pagos');

DECLARE @TableName sysname;
DECLARE cur CURSOR LOCAL FAST_FORWARD FOR SELECT TableName FROM @Tables;
OPEN cur;
FETCH NEXT FROM cur INTO @TableName;
WHILE @@FETCH_STATUS = 0
BEGIN
    IF COL_LENGTH(N'dbo.' + @TableName, N'IdTienda') IS NULL
        EXEC(N'ALTER TABLE dbo.' + @TableName + N' ADD IdTienda INT NULL');

    EXEC(N'UPDATE dbo.' + @TableName + N' SET IdTienda = 1 WHERE IdTienda IS NULL');

    IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.' + @TableName) AND name = N'IdTienda' AND is_nullable = 1)
        EXEC(N'ALTER TABLE dbo.' + @TableName + N' ALTER COLUMN IdTienda INT NOT NULL');

    IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_' + @TableName + N'_T_Tienda')
        EXEC(N'ALTER TABLE dbo.' + @TableName + N' ADD CONSTRAINT FK_' + @TableName + N'_T_Tienda FOREIGN KEY (IdTienda) REFERENCES dbo.T_Tienda(IdTienda)');

    FETCH NEXT FROM cur INTO @TableName;
END
CLOSE cur;
DEALLOCATE cur;
GO

IF COL_LENGTH(N'dbo.T_Ventas', N'IdAperturaCierreCaja') IS NULL
    ALTER TABLE dbo.T_Ventas ADD IdAperturaCierreCaja INT NULL;
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Ventas_T_AperturaCierreCaja')
    ALTER TABLE dbo.T_Ventas ADD CONSTRAINT FK_T_Ventas_T_AperturaCierreCaja
        FOREIGN KEY (IdAperturaCierreCaja) REFERENCES dbo.T_AperturaCierreCaja(IdApertura_Cierre_caja);
GO

IF OBJECT_ID(N'dbo.T_StockActual') IS NULL
BEGIN
    CREATE TABLE dbo.T_StockActual
    (
        IdTienda INT NOT NULL,
        IdProducto INT NOT NULL,
        CodigoLote NVARCHAR(20) NOT NULL,
        FechaVencimiento DATE NOT NULL,
        Cantidad DECIMAL(18,4) NOT NULL,
        CostoUnitario DECIMAL(18,4) NOT NULL,
        RowVersion ROWVERSION NOT NULL,
        CONSTRAINT PK_T_StockActual PRIMARY KEY (IdTienda, IdProducto, CodigoLote),
        CONSTRAINT FK_T_StockActual_T_Tienda FOREIGN KEY (IdTienda) REFERENCES dbo.T_Tienda(IdTienda),
        CONSTRAINT FK_T_StockActual_T_Productos FOREIGN KEY (IdProducto) REFERENCES dbo.T_Productos(IdProducto),
        CONSTRAINT CK_T_StockActual_Cantidad CHECK (Cantidad >= 0),
        CONSTRAINT CK_T_StockActual_Costo CHECK (CostoUnitario >= 0)
    );
END
GO

IF OBJECT_ID(N'dbo.T_InvoiceOutbox') IS NULL
BEGIN
    CREATE TABLE dbo.T_InvoiceOutbox
    (
        IdOutbox BIGINT IDENTITY(1,1) PRIMARY KEY,
        IdTienda INT NOT NULL,
        DocumentType NVARCHAR(20) NOT NULL,
        EntityId INT NOT NULL,
        RequestId UNIQUEIDENTIFIER NOT NULL,
        Payload NVARCHAR(MAX) NOT NULL,
        State NVARCHAR(20) NOT NULL,
        Attempts INT NOT NULL,
        NextAttemptAt DATETIME2(7) NULL,
        Response NVARCHAR(MAX) NULL,
        CreationDate DATETIME2(7) NOT NULL,
        UpdateDate DATETIME2(7) NULL,
        CONSTRAINT UQ_T_InvoiceOutbox_RequestId UNIQUE (RequestId),
        CONSTRAINT FK_T_InvoiceOutbox_T_Tienda FOREIGN KEY (IdTienda) REFERENCES dbo.T_Tienda(IdTienda)
    );
END
GO

IF OBJECT_ID(N'dbo.T_AuditLog') IS NULL
BEGIN
    CREATE TABLE dbo.T_AuditLog
    (
        IdAuditLog BIGINT IDENTITY(1,1) PRIMARY KEY,
        IdUserAction INT NULL,
        EntityName NVARCHAR(100) NOT NULL,
        EntityId NVARCHAR(50) NOT NULL,
        Action NVARCHAR(20) NOT NULL,
        Payload NVARCHAR(MAX) NULL,
        CreationDate DATETIME2(7) NOT NULL,
        CONSTRAINT FK_T_AuditLog_T_User FOREIGN KEY (IdUserAction) REFERENCES dbo.T_User(IdUser)
    );
END
GO

UPDATE dbo.T_Departament SET Code = RIGHT(N'00' + LTRIM(Code), 2) WHERE LEN(Code) < 2;
UPDATE dbo.T_City SET Code = RIGHT(N'00000' + LTRIM(Code), 5) WHERE LEN(Code) < 5;
GO

DECLARE @Indexes TABLE (TableName sysname NOT NULL, ColumnName sysname NOT NULL);
INSERT INTO @Indexes (TableName, ColumnName) VALUES
('T_Role', 'IdProfile'), ('T_User', 'IdRole'), ('T_User', 'IdCity'),
('T_Menu', 'IdMenuParent'), ('TR_User_Menu', 'IdMenu'), ('TR_User_Menu', 'IdUser'),
('T_City', 'IdDepartment'), ('T_Productos', 'IdCategoria'), ('T_Productos', 'IdMarca'),
('T_Productos', 'IdUnidadMedida'), ('T_Productos', 'IdTribute'),
('T_Proveedores', 'NumeroDocumento'), ('T_Cliente', 'IdTipoCliente'),
('T_PreciosProducto', 'IdProducto'), ('T_PreciosCliente', 'IdProducto'),
('T_PromocionesProductos', 'IdProducto'), ('T_ConversionesProducto', 'IdProductoHijo'),
('T_EntradasInventario', 'IdProveedor'), ('T_DetalleEntradasInventario', 'IdProducto'),
('T_SalidasInventario', 'IdProveedor'), ('T_DetalleSalidasInventario', 'IdProducto'),
('T_Ventas', 'IdCliente'), ('T_Ventas', 'IdVendedor'), ('T_Ventas', 'CreationDate'),
('T_DetalleVenta', 'IdVenta'), ('T_DetalleVenta', 'IdProducto'),
('T_PagosVenta', 'IdVenta'), ('T_AperturaCierreCaja', 'IdUserAction'),
('T_NotaCredito', 'IdVenta'), ('T_NotaCreditoDetalle', 'IdNotaCredito'),
('T_Ventas_Suspendidas', 'IdCliente'), ('T_DetalleVenta_Suspendidas', 'IdVenta_Suspendidas'),
('T_PagosVenta_Suspendidas', 'IdVenta_Suspendidas'), ('T_Cotizacion', 'IdCliente'),
('T_DetalleCotizacion', 'IdCotizacion'), ('T_CredencialesApi', 'IdGrupoApis'),
('T_StockActual', 'IdProducto'), ('T_InvoiceOutbox', 'State');

DECLARE @TableName2 sysname;
DECLARE @ColumnName sysname;
DECLARE cur2 CURSOR LOCAL FAST_FORWARD FOR SELECT TableName, ColumnName FROM @Indexes;
OPEN cur2;
FETCH NEXT FROM cur2 INTO @TableName2, @ColumnName;
WHILE @@FETCH_STATUS = 0
BEGIN
    DECLARE @IndexName sysname = N'IX_' + @TableName2 + N'_' + @ColumnName;
    IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.' + @TableName2) AND name = @IndexName)
        EXEC(N'CREATE INDEX ' + @IndexName + N' ON dbo.' + @TableName2 + N'(' + @ColumnName + N')');
    FETCH NEXT FROM cur2 INTO @TableName2, @ColumnName;
END
CLOSE cur2;
DEALLOCATE cur2;
GO

DECLARE @OldUnique nvarchar(256);
SELECT @OldUnique = i.name
FROM sys.indexes i
JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
WHERE i.object_id = OBJECT_ID(N'dbo.T_RangoNumeracion')
  AND i.is_unique = 1
  AND COL_NAME(ic.object_id, ic.column_id) = N'Prefijo'
  AND ic.key_ordinal = 1
  AND i.name NOT LIKE N'UIX_%';
IF @OldUnique IS NOT NULL
BEGIN
    DECLARE @DropUniqueSql nvarchar(max) =
        N'ALTER TABLE dbo.T_RangoNumeracion DROP CONSTRAINT ' + QUOTENAME(@OldUnique);
    EXEC(@DropUniqueSql);
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.T_RangoNumeracion') AND name = N'UIX_T_RangoNumeracion_Tienda_Tipo_Prefijo')
    CREATE UNIQUE INDEX UIX_T_RangoNumeracion_Tienda_Tipo_Prefijo
        ON dbo.T_RangoNumeracion(IdTienda, Id_TipoDocumentoRangoNumeracion, Prefijo);
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.T_Ventas') AND name = N'UIX_T_Ventas_Tienda_Consecutivo')
    CREATE UNIQUE INDEX UIX_T_Ventas_Tienda_Consecutivo
        ON dbo.T_Ventas(IdTienda, Prefijo, Consecutivo)
        WHERE Estado <> N'ANULADA';
GO

IF NOT EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.T_NotaCredito') AND name = N'UIX_T_NotaCredito_Tienda_Consecutivo')
    CREATE UNIQUE INDEX UIX_T_NotaCredito_Tienda_Consecutivo
        ON dbo.T_NotaCredito(IdTienda, Prefijo, Consecutivo);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_EntradasInventario_T_User')
    ALTER TABLE dbo.T_EntradasInventario ADD CONSTRAINT FK_T_EntradasInventario_T_User
        FOREIGN KEY (IdUserAction) REFERENCES dbo.T_User(IdUser);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Role_T_User')
    ALTER TABLE dbo.T_Role ADD CONSTRAINT FK_T_Role_T_User
        FOREIGN KEY (IdUserAction) REFERENCES dbo.T_User(IdUser);
GO

IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Producto_grupo_detalle_T_User')
    ALTER TABLE dbo.T_Producto_grupo_detalle ADD CONSTRAINT FK_T_Producto_grupo_detalle_T_User
        FOREIGN KEY (IdUserAction) REFERENCES dbo.T_User(IdUser);
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_DetalleVenta_Cantidad')
    ALTER TABLE dbo.T_DetalleVenta WITH CHECK ADD CONSTRAINT CK_T_DetalleVenta_Cantidad CHECK (Cantidad > 0);
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_DetalleVenta_Precio')
    ALTER TABLE dbo.T_DetalleVenta WITH CHECK ADD CONSTRAINT CK_T_DetalleVenta_Precio CHECK (PrecioUnitario >= 0);
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_DetalleEntradasInventario_Cantidad')
    ALTER TABLE dbo.T_DetalleEntradasInventario WITH CHECK ADD CONSTRAINT CK_T_DetalleEntradasInventario_Cantidad CHECK (Cantidad > 0);
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_DetalleSalidasInventario_Cantidad')
    ALTER TABLE dbo.T_DetalleSalidasInventario WITH CHECK ADD CONSTRAINT CK_T_DetalleSalidasInventario_Cantidad CHECK (Cantidad > 0);
GO

IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_PagosVenta_Monto')
    ALTER TABLE dbo.T_PagosVenta WITH CHECK ADD CONSTRAINT CK_T_PagosVenta_Monto CHECK (Monto >= 0);
GO
