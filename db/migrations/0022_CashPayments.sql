SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
IF COL_LENGTH(N'dbo.T_Pagos', N'IdTienda') IS NULL
BEGIN
    ALTER TABLE dbo.T_Pagos
    ADD IdTienda INT NULL CONSTRAINT DF_T_Pagos_IdTienda DEFAULT (1);
END;
GO
UPDATE p
SET IdTienda = ISNULL(u.IdTienda, 1)
FROM dbo.T_Pagos p
LEFT JOIN dbo.T_User u
  ON u.IdUser = p.IdUserAction
WHERE p.IdTienda IS NULL;
GO
IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.T_Pagos')
      AND name = N'IdTienda'
      AND is_nullable = 1
)
BEGIN
    ALTER TABLE dbo.T_Pagos ALTER COLUMN IdTienda INT NOT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Pagos', N'IdAperturaCierreCaja') IS NULL
BEGIN
    ALTER TABLE dbo.T_Pagos ADD IdAperturaCierreCaja INT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Pagos', N'IdProveedor') IS NULL
BEGIN
    ALTER TABLE dbo.T_Pagos ADD IdProveedor INT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Pagos', N'Categoria') IS NULL
BEGIN
    ALTER TABLE dbo.T_Pagos ADD Categoria NVARCHAR(30) NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Pagos', N'Referencia') IS NULL
BEGIN
    ALTER TABLE dbo.T_Pagos ADD Referencia NVARCHAR(50) NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Pagos', N'Estado') IS NULL
BEGIN
    ALTER TABLE dbo.T_Pagos
    ADD Estado NVARCHAR(20) NOT NULL CONSTRAINT DF_T_Pagos_Estado DEFAULT (N'REGISTRADO');
END;
GO
IF COL_LENGTH(N'dbo.T_Pagos', N'AnuladoAt') IS NULL
BEGIN
    ALTER TABLE dbo.T_Pagos ADD AnuladoAt DATETIME2(7) NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Pagos', N'AnuladoBy') IS NULL
BEGIN
    ALTER TABLE dbo.T_Pagos ADD AnuladoBy INT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Pagos', N'AnulacionMotivo') IS NULL
BEGIN
    ALTER TABLE dbo.T_Pagos ADD AnulacionMotivo NVARCHAR(200) NULL;
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Pagos_Tienda')
BEGIN
    ALTER TABLE dbo.T_Pagos WITH CHECK
    ADD CONSTRAINT FK_T_Pagos_Tienda
        FOREIGN KEY (IdTienda) REFERENCES dbo.T_Tienda(IdTienda);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Pagos_AperturaCierreCaja')
BEGIN
    ALTER TABLE dbo.T_Pagos WITH CHECK
    ADD CONSTRAINT FK_T_Pagos_AperturaCierreCaja
        FOREIGN KEY (IdAperturaCierreCaja) REFERENCES dbo.T_AperturaCierreCaja(IdApertura_Cierre_caja);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Pagos_Proveedor')
BEGIN
    ALTER TABLE dbo.T_Pagos WITH CHECK
    ADD CONSTRAINT FK_T_Pagos_Proveedor
        FOREIGN KEY (IdProveedor) REFERENCES dbo.T_Proveedores(IdProveedor);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Pagos_AnuladoBy')
BEGIN
    ALTER TABLE dbo.T_Pagos WITH CHECK
    ADD CONSTRAINT FK_T_Pagos_AnuladoBy
        FOREIGN KEY (AnuladoBy) REFERENCES dbo.T_User(IdUser);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_Pagos_ValorPago')
   AND NOT EXISTS (SELECT 1 FROM dbo.T_Pagos WHERE ValorPago IS NOT NULL AND ValorPago <= 0)
BEGIN
    ALTER TABLE dbo.T_Pagos WITH CHECK
    ADD CONSTRAINT CK_T_Pagos_ValorPago CHECK (ValorPago IS NULL OR ValorPago > 0);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_Pagos_Estado')
BEGIN
    ALTER TABLE dbo.T_Pagos WITH CHECK
    ADD CONSTRAINT CK_T_Pagos_Estado CHECK (Estado IN (N'REGISTRADO', N'ANULADO'));
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_Pagos_Categoria')
BEGIN
    ALTER TABLE dbo.T_Pagos WITH CHECK
    ADD CONSTRAINT CK_T_Pagos_Categoria
        CHECK (Categoria IS NULL OR Categoria IN (N'PAGO_PROVEEDOR', N'GASTO_OPERATIVO', N'DEVOLUCION', N'OTRO'));
END;
GO
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_T_Pagos_Tenant_Tienda_Sesion_Estado'
      AND object_id = OBJECT_ID(N'dbo.T_Pagos')
)
BEGIN
    CREATE INDEX IX_T_Pagos_Tenant_Tienda_Sesion_Estado
    ON dbo.T_Pagos (TenantId, IdTienda, IdAperturaCierreCaja, Estado)
    INCLUDE (ValorPago, Categoria);
END;
GO
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_T_Pagos_Tenant_Proveedor'
      AND object_id = OBJECT_ID(N'dbo.T_Pagos')
)
BEGIN
    CREATE INDEX IX_T_Pagos_Tenant_Proveedor
    ON dbo.T_Pagos (TenantId, IdProveedor)
    INCLUDE (ValorPago);
END;
GO
IF COL_LENGTH(N'dbo.T_AperturaCierreCaja', N'SalidasEfectivo') IS NULL
BEGIN
    ALTER TABLE dbo.T_AperturaCierreCaja ADD SalidasEfectivo DECIMAL(10,2) NULL;
END;
GO
