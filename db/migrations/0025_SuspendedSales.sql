SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
IF COL_LENGTH(N'dbo.T_Ventas_Suspendidas', N'IdTienda') IS NULL
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas
    ADD IdTienda INT NULL CONSTRAINT DF_T_Ventas_Suspendidas_IdTienda DEFAULT (1);
END;
GO
UPDATE v
SET IdTienda = ISNULL(u.IdTienda, 1)
FROM dbo.T_Ventas_Suspendidas v
LEFT JOIN dbo.T_User u
  ON u.IdUser = v.IdUserAction
WHERE v.IdTienda IS NULL;
GO
IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.T_Ventas_Suspendidas')
      AND name = N'IdTienda'
      AND is_nullable = 1
)
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas ALTER COLUMN IdTienda INT NOT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Ventas_Suspendidas', N'Estado') IS NULL
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas
    ADD Estado NVARCHAR(20) NOT NULL CONSTRAINT DF_T_Ventas_Suspendidas_Estado DEFAULT (N'SUSPENDIDA');
END;
GO
IF COL_LENGTH(N'dbo.T_Ventas_Suspendidas', N'IdVenta') IS NULL
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas ADD IdVenta INT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Ventas_Suspendidas', N'IdCotizacion') IS NULL
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas ADD IdCotizacion INT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Ventas_Suspendidas', N'EstadoAt') IS NULL
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas ADD EstadoAt DATETIME2(7) NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Ventas_Suspendidas', N'EstadoBy') IS NULL
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas ADD EstadoBy INT NULL;
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Ventas_Suspendidas_Tienda')
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas WITH CHECK
    ADD CONSTRAINT FK_T_Ventas_Suspendidas_Tienda
        FOREIGN KEY (IdTienda) REFERENCES dbo.T_Tienda(IdTienda);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Ventas_Suspendidas_Venta')
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas WITH CHECK
    ADD CONSTRAINT FK_T_Ventas_Suspendidas_Venta
        FOREIGN KEY (IdVenta) REFERENCES dbo.T_Ventas(IdVenta);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Ventas_Suspendidas_Cotizacion')
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas WITH CHECK
    ADD CONSTRAINT FK_T_Ventas_Suspendidas_Cotizacion
        FOREIGN KEY (IdCotizacion) REFERENCES dbo.T_Cotizacion(IdCotizacion);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Ventas_Suspendidas_EstadoBy')
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas WITH CHECK
    ADD CONSTRAINT FK_T_Ventas_Suspendidas_EstadoBy
        FOREIGN KEY (EstadoBy) REFERENCES dbo.T_User(IdUser);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_Ventas_Suspendidas_Estado')
BEGIN
    ALTER TABLE dbo.T_Ventas_Suspendidas WITH CHECK
    ADD CONSTRAINT CK_T_Ventas_Suspendidas_Estado
        CHECK (Estado IN (N'SUSPENDIDA', N'FACTURADA', N'ANULADA'));
END;
GO
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_T_Ventas_Suspendidas_Tenant_Tienda_Estado_Usuario'
      AND object_id = OBJECT_ID(N'dbo.T_Ventas_Suspendidas')
)
BEGIN
    CREATE INDEX IX_T_Ventas_Suspendidas_Tenant_Tienda_Estado_Usuario
    ON dbo.T_Ventas_Suspendidas (TenantId, IdTienda, Estado, IdUserAction, CreationDate)
    INCLUDE (IdVenta, IdCotizacion);
END;
GO
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_T_Ventas_Suspendidas_IdVenta'
      AND object_id = OBJECT_ID(N'dbo.T_Ventas_Suspendidas')
)
BEGIN
    CREATE INDEX IX_T_Ventas_Suspendidas_IdVenta
    ON dbo.T_Ventas_Suspendidas (TenantId, IdVenta);
END;
GO
