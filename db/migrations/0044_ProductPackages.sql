SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.T_ProductoPaqueteComponentes', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_ProductoPaqueteComponentes
    (
        IdComponente INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_T_ProductoPaqueteComponentes PRIMARY KEY,
        TenantId INT NOT NULL,
        IdProductoPaquete INT NOT NULL,
        IdProducto INT NOT NULL,
        IdPresentacion INT NULL,
        Cantidad DECIMAL(18, 4) NOT NULL,
        CantidadBase DECIMAL(18, 4) NOT NULL,
        FactorPresentacion DECIMAL(18, 6) NOT NULL CONSTRAINT DF_T_ProductoPaqueteComponentes_Factor DEFAULT (1),
        Orden INT NOT NULL CONSTRAINT DF_T_ProductoPaqueteComponentes_Orden DEFAULT (0),
        CreationDate DATETIME2(7) NOT NULL CONSTRAINT DF_T_ProductoPaqueteComponentes_CreationDate DEFAULT (SYSUTCDATETIME()),
        UpdateDate DATETIME2(7) NULL,
        IdUserAction INT NULL,
        CONSTRAINT FK_T_ProductoPaqueteComponentes_Tenant FOREIGN KEY (TenantId) REFERENCES dbo.T_Tenant(TenantId),
        CONSTRAINT FK_T_ProductoPaqueteComponentes_Paquete FOREIGN KEY (IdProductoPaquete) REFERENCES dbo.T_Productos(IdProducto),
        CONSTRAINT FK_T_ProductoPaqueteComponentes_Producto FOREIGN KEY (IdProducto) REFERENCES dbo.T_Productos(IdProducto),
        CONSTRAINT FK_T_ProductoPaqueteComponentes_Presentacion FOREIGN KEY (IdPresentacion) REFERENCES dbo.T_ProductoPresentaciones(IdPresentacion),
        CONSTRAINT FK_T_ProductoPaqueteComponentes_User FOREIGN KEY (IdUserAction) REFERENCES dbo.T_User(IdUser),
        CONSTRAINT CK_T_ProductoPaqueteComponentes_Cantidad CHECK (Cantidad > 0),
        CONSTRAINT CK_T_ProductoPaqueteComponentes_CantidadBase CHECK (CantidadBase > 0),
        CONSTRAINT CK_T_ProductoPaqueteComponentes_Factor CHECK (FactorPresentacion > 0),
        CONSTRAINT CK_T_ProductoPaqueteComponentes_NoSelf CHECK (IdProductoPaquete <> IdProducto)
    );
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_T_ProductoPaqueteComponentes'
      AND object_id = OBJECT_ID(N'dbo.T_ProductoPaqueteComponentes')
)
BEGIN
    CREATE UNIQUE INDEX UX_T_ProductoPaqueteComponentes
    ON dbo.T_ProductoPaqueteComponentes (TenantId, IdProductoPaquete, IdProducto, IdPresentacion);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_ProductoPaqueteComponentes_Paquete'
      AND object_id = OBJECT_ID(N'dbo.T_ProductoPaqueteComponentes')
)
BEGIN
    CREATE INDEX IX_T_ProductoPaqueteComponentes_Paquete
    ON dbo.T_ProductoPaqueteComponentes (TenantId, IdProductoPaquete, Orden);
END;
GO

IF OBJECT_ID(N'dbo.T_ArmadoPaquete', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_ArmadoPaquete
    (
        IdArmado INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_T_ArmadoPaquete PRIMARY KEY,
        TenantId INT NOT NULL,
        IdTienda INT NOT NULL,
        Numero NVARCHAR(20) NULL,
        IdProductoPaquete INT NOT NULL,
        Cantidad DECIMAL(18, 4) NOT NULL,
        CodigoLote NVARCHAR(20) NULL,
        FechaVencimiento DATE NULL,
        CostoTotal DECIMAL(18, 4) NOT NULL CONSTRAINT DF_T_ArmadoPaquete_CostoTotal DEFAULT (0),
        CostoUnitario DECIMAL(18, 4) NOT NULL CONSTRAINT DF_T_ArmadoPaquete_CostoUnitario DEFAULT (0),
        Comentario NVARCHAR(255) NULL,
        Estado NVARCHAR(20) NOT NULL CONSTRAINT DF_T_ArmadoPaquete_Estado DEFAULT (N'REGISTRADO'),
        CreationDate DATETIME2(7) NOT NULL CONSTRAINT DF_T_ArmadoPaquete_CreationDate DEFAULT (SYSUTCDATETIME()),
        UpdateDate DATETIME2(7) NULL,
        IdUserAction INT NOT NULL,
        AnuladoAt DATETIME2(7) NULL,
        IdUserActionAnulacion INT NULL,
        CONSTRAINT FK_T_ArmadoPaquete_Tenant FOREIGN KEY (TenantId) REFERENCES dbo.T_Tenant(TenantId),
        CONSTRAINT FK_T_ArmadoPaquete_Tienda FOREIGN KEY (IdTienda) REFERENCES dbo.T_Tienda(IdTienda),
        CONSTRAINT FK_T_ArmadoPaquete_Producto FOREIGN KEY (IdProductoPaquete) REFERENCES dbo.T_Productos(IdProducto),
        CONSTRAINT FK_T_ArmadoPaquete_User FOREIGN KEY (IdUserAction) REFERENCES dbo.T_User(IdUser),
        CONSTRAINT FK_T_ArmadoPaquete_UserAnulacion FOREIGN KEY (IdUserActionAnulacion) REFERENCES dbo.T_User(IdUser),
        CONSTRAINT CK_T_ArmadoPaquete_Cantidad CHECK (Cantidad > 0),
        CONSTRAINT CK_T_ArmadoPaquete_Estado CHECK (Estado IN (N'REGISTRADO', N'ANULADO'))
    );
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_T_ArmadoPaquete_Lote'
      AND object_id = OBJECT_ID(N'dbo.T_ArmadoPaquete')
)
BEGIN
    CREATE UNIQUE INDEX UX_T_ArmadoPaquete_Lote
    ON dbo.T_ArmadoPaquete (TenantId, IdTienda, CodigoLote)
    WHERE CodigoLote IS NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_ArmadoPaquete_Fecha'
      AND object_id = OBJECT_ID(N'dbo.T_ArmadoPaquete')
)
BEGIN
    CREATE INDEX IX_T_ArmadoPaquete_Fecha
    ON dbo.T_ArmadoPaquete (TenantId, IdTienda, CreationDate DESC);
END;
GO

IF OBJECT_ID(N'dbo.T_ArmadoPaqueteDetalle', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_ArmadoPaqueteDetalle
    (
        IdDetalleArmado INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_T_ArmadoPaqueteDetalle PRIMARY KEY,
        TenantId INT NOT NULL,
        IdArmado INT NOT NULL,
        IdProducto INT NOT NULL,
        IdPresentacion INT NULL,
        NombrePresentacion NVARCHAR(50) NULL,
        FactorPresentacion DECIMAL(18, 6) NOT NULL CONSTRAINT DF_T_ArmadoPaqueteDetalle_Factor DEFAULT (1),
        CantidadBase DECIMAL(18, 4) NOT NULL,
        CantidadPresentacion DECIMAL(18, 4) NOT NULL,
        CantidadPorPaquete DECIMAL(18, 4) NOT NULL,
        CostoUnitario DECIMAL(18, 4) NOT NULL,
        CodigoLote NVARCHAR(20) NOT NULL,
        FechaVencimiento DATE NOT NULL,
        CreationDate DATETIME2(7) NOT NULL CONSTRAINT DF_T_ArmadoPaqueteDetalle_CreationDate DEFAULT (SYSUTCDATETIME()),
        IdUserAction INT NOT NULL,
        CONSTRAINT FK_T_ArmadoPaqueteDetalle_Tenant FOREIGN KEY (TenantId) REFERENCES dbo.T_Tenant(TenantId),
        CONSTRAINT FK_T_ArmadoPaqueteDetalle_Armado FOREIGN KEY (IdArmado) REFERENCES dbo.T_ArmadoPaquete(IdArmado),
        CONSTRAINT FK_T_ArmadoPaqueteDetalle_Producto FOREIGN KEY (IdProducto) REFERENCES dbo.T_Productos(IdProducto),
        CONSTRAINT FK_T_ArmadoPaqueteDetalle_Presentacion FOREIGN KEY (IdPresentacion) REFERENCES dbo.T_ProductoPresentaciones(IdPresentacion),
        CONSTRAINT FK_T_ArmadoPaqueteDetalle_User FOREIGN KEY (IdUserAction) REFERENCES dbo.T_User(IdUser),
        CONSTRAINT CK_T_ArmadoPaqueteDetalle_Cantidad CHECK (CantidadBase > 0),
        CONSTRAINT CK_T_ArmadoPaqueteDetalle_CantidadPorPaquete CHECK (CantidadPorPaquete > 0),
        CONSTRAINT CK_T_ArmadoPaqueteDetalle_Costo CHECK (CostoUnitario >= 0)
    );
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_ArmadoPaqueteDetalle_Armado'
      AND object_id = OBJECT_ID(N'dbo.T_ArmadoPaqueteDetalle')
)
BEGIN
    CREATE INDEX IX_T_ArmadoPaqueteDetalle_Armado
    ON dbo.T_ArmadoPaqueteDetalle (TenantId, IdArmado);
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.T_TipoEntrada WHERE Nombre = N'Armado de paquete')
    INSERT INTO dbo.T_TipoEntrada (Nombre) VALUES (N'Armado de paquete');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.T_TipoEntrada WHERE Nombre = N'Anulación de armado')
    INSERT INTO dbo.T_TipoEntrada (Nombre) VALUES (N'Anulación de armado');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.T_TipoSalida WHERE Nombre = N'Armado de paquete')
    INSERT INTO dbo.T_TipoSalida (Nombre) VALUES (N'Armado de paquete');
GO

IF NOT EXISTS (SELECT 1 FROM dbo.T_TipoSalida WHERE Nombre = N'Anulación de armado')
    INSERT INTO dbo.T_TipoSalida (Nombre) VALUES (N'Anulación de armado');
GO

IF OBJECT_ID(N'dbo.TRG_Tenant_T_ProductoPaqueteComponentes', N'TR') IS NOT NULL
    DROP TRIGGER dbo.TRG_Tenant_T_ProductoPaqueteComponentes;
GO
CREATE TRIGGER dbo.TRG_Tenant_T_ProductoPaqueteComponentes
ON dbo.T_ProductoPaqueteComponentes
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Ctx INT = dbo.fn_SbxCurrentTenantId();
    IF @Ctx IS NULL RETURN;
    IF EXISTS (SELECT 1 FROM inserted WHERE TenantId IS NULL OR TenantId <> @Ctx)
    BEGIN
        RAISERROR(N'Tenant inválido para T_ProductoPaqueteComponentes.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END
END;
GO

IF OBJECT_ID(N'dbo.TRG_Tenant_T_ArmadoPaquete', N'TR') IS NOT NULL
    DROP TRIGGER dbo.TRG_Tenant_T_ArmadoPaquete;
GO
CREATE TRIGGER dbo.TRG_Tenant_T_ArmadoPaquete
ON dbo.T_ArmadoPaquete
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Ctx INT = dbo.fn_SbxCurrentTenantId();
    IF @Ctx IS NULL RETURN;
    IF EXISTS (SELECT 1 FROM inserted WHERE TenantId IS NULL OR TenantId <> @Ctx)
    BEGIN
        RAISERROR(N'Tenant inválido para T_ArmadoPaquete.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END
END;
GO

IF OBJECT_ID(N'dbo.TRG_Tenant_T_ArmadoPaqueteDetalle', N'TR') IS NOT NULL
    DROP TRIGGER dbo.TRG_Tenant_T_ArmadoPaqueteDetalle;
GO
CREATE TRIGGER dbo.TRG_Tenant_T_ArmadoPaqueteDetalle
ON dbo.T_ArmadoPaqueteDetalle
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Ctx INT = dbo.fn_SbxCurrentTenantId();
    IF @Ctx IS NULL RETURN;
    IF EXISTS (SELECT 1 FROM inserted WHERE TenantId IS NULL OR TenantId <> @Ctx)
    BEGIN
        RAISERROR(N'Tenant inválido para T_ArmadoPaqueteDetalle.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END
END;
GO
