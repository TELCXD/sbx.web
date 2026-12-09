SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
IF COL_LENGTH(N'dbo.T_Gastos', N'IdTienda') IS NULL
BEGIN
    ALTER TABLE dbo.T_Gastos
    ADD IdTienda INT NULL CONSTRAINT DF_T_Gastos_IdTienda DEFAULT (1);
END;
GO
UPDATE g
SET IdTienda = ISNULL(u.IdTienda, 1)
FROM dbo.T_Gastos g
LEFT JOIN dbo.T_User u
  ON u.IdUser = g.IdUserAction
WHERE g.IdTienda IS NULL;
GO
IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.T_Gastos')
      AND name = N'IdTienda'
      AND is_nullable = 1
)
BEGIN
    ALTER TABLE dbo.T_Gastos ALTER COLUMN IdTienda INT NOT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Gastos', N'FechaGasto') IS NULL
BEGIN
    ALTER TABLE dbo.T_Gastos ADD FechaGasto DATE NULL;
END;
GO
UPDATE dbo.T_Gastos
SET FechaGasto = COALESCE(CAST(CreationDate AS DATE), CAST(GETDATE() AS DATE))
WHERE FechaGasto IS NULL;
GO
IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.T_Gastos')
      AND name = N'FechaGasto'
      AND is_nullable = 1
)
BEGIN
    ALTER TABLE dbo.T_Gastos ALTER COLUMN FechaGasto DATE NOT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Gastos', N'IdProveedor') IS NULL
BEGIN
    ALTER TABLE dbo.T_Gastos ADD IdProveedor INT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Gastos', N'Referencia') IS NULL
BEGIN
    ALTER TABLE dbo.T_Gastos ADD Referencia NVARCHAR(50) NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Gastos', N'Estado') IS NULL
BEGIN
    ALTER TABLE dbo.T_Gastos
    ADD Estado NVARCHAR(20) NOT NULL CONSTRAINT DF_T_Gastos_Estado DEFAULT (N'REGISTRADO');
END;
GO
IF COL_LENGTH(N'dbo.T_Gastos', N'AnuladoAt') IS NULL
BEGIN
    ALTER TABLE dbo.T_Gastos ADD AnuladoAt DATETIME2(7) NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Gastos', N'AnuladoBy') IS NULL
BEGIN
    ALTER TABLE dbo.T_Gastos ADD AnuladoBy INT NULL;
END;
GO
IF COL_LENGTH(N'dbo.T_Gastos', N'AnulacionMotivo') IS NULL
BEGIN
    ALTER TABLE dbo.T_Gastos ADD AnulacionMotivo NVARCHAR(200) NULL;
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Gastos_Tienda')
BEGIN
    ALTER TABLE dbo.T_Gastos WITH CHECK
    ADD CONSTRAINT FK_T_Gastos_Tienda
        FOREIGN KEY (IdTienda) REFERENCES dbo.T_Tienda(IdTienda);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Gastos_Proveedor')
BEGIN
    ALTER TABLE dbo.T_Gastos WITH CHECK
    ADD CONSTRAINT FK_T_Gastos_Proveedor
        FOREIGN KEY (IdProveedor) REFERENCES dbo.T_Proveedores(IdProveedor);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_Gastos_AnuladoBy')
BEGIN
    ALTER TABLE dbo.T_Gastos WITH CHECK
    ADD CONSTRAINT FK_T_Gastos_AnuladoBy
        FOREIGN KEY (AnuladoBy) REFERENCES dbo.T_User(IdUser);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_Gastos_ValorGasto')
   AND NOT EXISTS (SELECT 1 FROM dbo.T_Gastos WHERE ValorGasto IS NOT NULL AND ValorGasto <= 0)
BEGIN
    ALTER TABLE dbo.T_Gastos WITH CHECK
    ADD CONSTRAINT CK_T_Gastos_ValorGasto CHECK (ValorGasto IS NULL OR ValorGasto > 0);
END;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_Gastos_Estado')
BEGIN
    ALTER TABLE dbo.T_Gastos WITH CHECK
    ADD CONSTRAINT CK_T_Gastos_Estado CHECK (Estado IN (N'REGISTRADO', N'ANULADO'));
END;
GO
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_T_Gastos_Tenant_Tienda_Fecha_Estado'
      AND object_id = OBJECT_ID(N'dbo.T_Gastos')
)
BEGIN
    CREATE INDEX IX_T_Gastos_Tenant_Tienda_Fecha_Estado
    ON dbo.T_Gastos (TenantId, IdTienda, FechaGasto, Estado)
    INCLUDE (ValorGasto, Categoria, Subcategoria);
END;
GO
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_T_Gastos_Tenant_Tienda_Usuario'
      AND object_id = OBJECT_ID(N'dbo.T_Gastos')
)
BEGIN
    CREATE INDEX IX_T_Gastos_Tenant_Tienda_Usuario
    ON dbo.T_Gastos (TenantId, IdTienda, IdUserAction)
    INCLUDE (ValorGasto, Estado);
END;
GO
IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'IX_T_Gastos_Tenant_Proveedor'
      AND object_id = OBJECT_ID(N'dbo.T_Gastos')
)
BEGIN
    CREATE INDEX IX_T_Gastos_Tenant_Proveedor
    ON dbo.T_Gastos (TenantId, IdProveedor)
    INCLUDE (ValorGasto);
END;
GO
DECLARE @IdMenuGastos INT = (
    SELECT TOP (1) IdMenu
    FROM dbo.T_Menu
    WHERE MenuName = N'Gasto'
       OR MenuURL = N'Gastos'
);

IF @IdMenuGastos IS NOT NULL
BEGIN
    INSERT INTO dbo.TR_User_Menu
        (IdMenu, IdUser, ToRead, ToCreate, ToUpdate, ToDelete, Active, CreationDate, IdUserAction, TenantId)
    SELECT
        @IdMenuGastos,
        u.IdUser,
        1,
        1,
        1,
        1,
        1,
        SYSUTCDATETIME(),
        1,
        u.TenantId
    FROM dbo.T_User u
    WHERE u.Active = 1
      AND NOT EXISTS
      (
          SELECT 1
          FROM dbo.TR_User_Menu um
          WHERE um.IdMenu = @IdMenuGastos
            AND um.IdUser = u.IdUser
            AND um.TenantId = u.TenantId
      );
END;
GO
