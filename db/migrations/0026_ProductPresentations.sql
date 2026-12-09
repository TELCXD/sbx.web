SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
IF COL_LENGTH(N'dbo.T_UnidadMedida', N'EsPeso') IS NULL
BEGIN
    ALTER TABLE dbo.T_UnidadMedida
    ADD EsPeso BIT NOT NULL CONSTRAINT DF_T_UnidadMedida_EsPeso DEFAULT (0);
END;
GO
UPDATE dbo.T_UnidadMedida
SET EsPeso = 1
WHERE Code IN (N'KGM', N'LBR');
GO
IF COL_LENGTH(N'dbo.T_Productos', N'TipoVenta') IS NULL
BEGIN
    ALTER TABLE dbo.T_Productos
    ADD TipoVenta NVARCHAR(20) NOT NULL CONSTRAINT DF_T_Productos_TipoVenta DEFAULT (N'UNIDAD');
END;
GO
UPDATE p
SET TipoVenta = N'PESO'
FROM dbo.T_Productos p
INNER JOIN dbo.T_UnidadMedida u
    ON u.IdUnidadMedida = p.IdUnidadMedida
WHERE u.EsPeso = 1;
GO
IF NOT EXISTS (SELECT 1 FROM sys.check_constraints WHERE name = N'CK_T_Productos_TipoVenta')
BEGIN
    ALTER TABLE dbo.T_Productos WITH CHECK
    ADD CONSTRAINT CK_T_Productos_TipoVenta CHECK (TipoVenta IN (N'UNIDAD', N'PESO'));
END;
GO
IF OBJECT_ID(N'dbo.T_ProductoPresentaciones', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_ProductoPresentaciones
    (
        IdPresentacion INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_T_ProductoPresentaciones PRIMARY KEY,
        TenantId INT NOT NULL,
        IdProducto INT NOT NULL,
        IdPresentacionPadre INT NULL,
        Nombre NVARCHAR(50) NOT NULL,
        CantidadEnPadre DECIMAL(18, 6) NULL,
        FactorBase DECIMAL(18, 6) NOT NULL,
        PrecioVenta DECIMAL(10, 2) NOT NULL,
        CodigoBarras NVARCHAR(50) NULL,
        PermiteCantidadDecimal BIT NOT NULL CONSTRAINT DF_T_ProductoPresentaciones_PermiteDecimal DEFAULT (0),
        EsBase BIT NOT NULL CONSTRAINT DF_T_ProductoPresentaciones_EsBase DEFAULT (0),
        Activo BIT NOT NULL CONSTRAINT DF_T_ProductoPresentaciones_Activo DEFAULT (1),
        Orden INT NOT NULL CONSTRAINT DF_T_ProductoPresentaciones_Orden DEFAULT (0),
        CreationDate DATETIME2(7) NOT NULL CONSTRAINT DF_T_ProductoPresentaciones_CreationDate DEFAULT (SYSUTCDATETIME()),
        UpdateDate DATETIME2(7) NULL,
        IdUserAction INT NULL,
        CONSTRAINT FK_T_ProductoPresentaciones_Tenant FOREIGN KEY (TenantId) REFERENCES dbo.T_Tenant(TenantId),
        CONSTRAINT FK_T_ProductoPresentaciones_Producto FOREIGN KEY (IdProducto) REFERENCES dbo.T_Productos(IdProducto),
        CONSTRAINT FK_T_ProductoPresentaciones_Padre FOREIGN KEY (IdPresentacionPadre) REFERENCES dbo.T_ProductoPresentaciones(IdPresentacion),
        CONSTRAINT FK_T_ProductoPresentaciones_User FOREIGN KEY (IdUserAction) REFERENCES dbo.T_User(IdUser),
        CONSTRAINT CK_T_ProductoPresentaciones_Factor CHECK (FactorBase > 0),
        CONSTRAINT CK_T_ProductoPresentaciones_Precio CHECK (PrecioVenta >= 0),
        CONSTRAINT CK_T_ProductoPresentaciones_CantidadPadre CHECK (CantidadEnPadre IS NULL OR CantidadEnPadre > 0)
    );
END;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_T_ProductoPresentaciones_Base'
      AND object_id = OBJECT_ID(N'dbo.T_ProductoPresentaciones')
)
BEGIN
    CREATE UNIQUE INDEX UX_T_ProductoPresentaciones_Base
    ON dbo.T_ProductoPresentaciones (TenantId, IdProducto)
    WHERE EsBase = 1;
END;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_T_ProductoPresentaciones_Nombre'
      AND object_id = OBJECT_ID(N'dbo.T_ProductoPresentaciones')
)
BEGIN
    CREATE UNIQUE INDEX UX_T_ProductoPresentaciones_Nombre
    ON dbo.T_ProductoPresentaciones (TenantId, IdProducto, Nombre);
END;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_T_ProductoPresentaciones_Barras'
      AND object_id = OBJECT_ID(N'dbo.T_ProductoPresentaciones')
)
BEGIN
    CREATE UNIQUE INDEX UX_T_ProductoPresentaciones_Barras
    ON dbo.T_ProductoPresentaciones (TenantId, IdProducto, CodigoBarras)
    WHERE CodigoBarras IS NOT NULL;
END;
GO
IF OBJECT_ID(N'dbo.TRG_Tenant_T_ProductoPresentaciones', N'TR') IS NOT NULL
    DROP TRIGGER dbo.TRG_Tenant_T_ProductoPresentaciones;
GO
CREATE TRIGGER dbo.TRG_Tenant_T_ProductoPresentaciones
ON dbo.T_ProductoPresentaciones
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;
    DECLARE @Ctx INT = dbo.fn_SbxCurrentTenantId();
    IF @Ctx IS NULL RETURN;
    IF EXISTS (SELECT 1 FROM inserted WHERE TenantId IS NULL OR TenantId <> @Ctx)
    BEGIN
        RAISERROR(N'Tenant inválido para T_ProductoPresentaciones.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END
END;
GO
INSERT INTO dbo.T_ProductoPresentaciones
    (TenantId, IdProducto, IdPresentacionPadre, Nombre, CantidadEnPadre, FactorBase,
     PrecioVenta, CodigoBarras, PermiteCantidadDecimal, EsBase, Activo, Orden,
     CreationDate, IdUserAction)
SELECT
    p.TenantId,
    p.IdProducto,
    NULL,
    COALESCE(NULLIF(LTRIM(RTRIM(u.Nombre)), N''), N'Unidad'),
    NULL,
    1,
    ISNULL(p.PrecioBase, 0),
    p.CodigoBarras,
    CASE WHEN ISNULL(u.EsPeso, 0) = 1 THEN 1 ELSE 0 END,
    1,
    1,
    0,
    SYSUTCDATETIME(),
    p.IdUserAction
FROM dbo.T_Productos p
LEFT JOIN dbo.T_UnidadMedida u
    ON u.IdUnidadMedida = p.IdUnidadMedida
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.T_ProductoPresentaciones pp
    WHERE pp.TenantId = p.TenantId
      AND pp.IdProducto = p.IdProducto
      AND pp.EsBase = 1
);
GO
IF COL_LENGTH(N'dbo.T_DetalleVenta', N'IdPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta ADD IdPresentacion INT NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta', N'NombrePresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta ADD NombrePresentacion NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta', N'FactorPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta ADD FactorPresentacion DECIMAL(18,6) NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta', N'CantidadBase') IS NULL
    ALTER TABLE dbo.T_DetalleVenta ADD CantidadBase DECIMAL(18,4) NULL;
GO
UPDATE dbo.T_DetalleVenta
SET CantidadBase = Cantidad
WHERE CantidadBase IS NULL;
GO
UPDATE d
SET IdPresentacion = pp.IdPresentacion,
    NombrePresentacion = COALESCE(NULLIF(LTRIM(RTRIM(d.UnidadMedida)), N''), pp.Nombre),
    FactorPresentacion = ISNULL(d.FactorPresentacion, 1)
FROM dbo.T_DetalleVenta d
LEFT JOIN dbo.T_ProductoPresentaciones pp
    ON pp.TenantId = d.TenantId
   AND pp.IdProducto = d.IdProducto
   AND pp.EsBase = 1
WHERE d.IdPresentacion IS NULL;
GO
ALTER TABLE dbo.T_DetalleVenta ALTER COLUMN Cantidad DECIMAL(18,4) NOT NULL;
ALTER TABLE dbo.T_DetalleVenta ALTER COLUMN CantidadBase DECIMAL(18,4) NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_DetalleVenta_Presentacion')
BEGIN
    ALTER TABLE dbo.T_DetalleVenta WITH CHECK
    ADD CONSTRAINT FK_T_DetalleVenta_Presentacion
        FOREIGN KEY (IdPresentacion) REFERENCES dbo.T_ProductoPresentaciones(IdPresentacion);
END;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_DetalleVenta_Presentacion'
      AND object_id = OBJECT_ID(N'dbo.T_DetalleVenta')
)
    CREATE INDEX IX_T_DetalleVenta_Presentacion ON dbo.T_DetalleVenta (TenantId, IdPresentacion);
GO
IF COL_LENGTH(N'dbo.T_DetalleVenta_Suspendidas', N'IdPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas ADD IdPresentacion INT NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta_Suspendidas', N'NombrePresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas ADD NombrePresentacion NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta_Suspendidas', N'FactorPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas ADD FactorPresentacion DECIMAL(18,6) NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta_Suspendidas', N'CantidadBase') IS NULL
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas ADD CantidadBase DECIMAL(18,4) NULL;
GO
UPDATE dbo.T_DetalleVenta_Suspendidas
SET CantidadBase = Cantidad
WHERE CantidadBase IS NULL;
GO
UPDATE d
SET IdPresentacion = pp.IdPresentacion,
    NombrePresentacion = COALESCE(NULLIF(LTRIM(RTRIM(d.UnidadMedida)), N''), pp.Nombre),
    FactorPresentacion = ISNULL(d.FactorPresentacion, 1)
FROM dbo.T_DetalleVenta_Suspendidas d
LEFT JOIN dbo.T_ProductoPresentaciones pp
    ON pp.TenantId = d.TenantId
   AND pp.IdProducto = d.IdProducto
   AND pp.EsBase = 1
WHERE d.IdPresentacion IS NULL;
GO
ALTER TABLE dbo.T_DetalleVenta_Suspendidas ALTER COLUMN Cantidad DECIMAL(18,4) NOT NULL;
ALTER TABLE dbo.T_DetalleVenta_Suspendidas ALTER COLUMN CantidadBase DECIMAL(18,4) NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_DetalleVenta_Suspendidas_Presentacion')
BEGIN
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas WITH CHECK
    ADD CONSTRAINT FK_T_DetalleVenta_Suspendidas_Presentacion
        FOREIGN KEY (IdPresentacion) REFERENCES dbo.T_ProductoPresentaciones(IdPresentacion);
END;
GO
IF COL_LENGTH(N'dbo.T_DetalleCotizacion', N'IdPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleCotizacion ADD IdPresentacion INT NULL;
IF COL_LENGTH(N'dbo.T_DetalleCotizacion', N'NombrePresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleCotizacion ADD NombrePresentacion NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.T_DetalleCotizacion', N'FactorPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleCotizacion ADD FactorPresentacion DECIMAL(18,6) NULL;
IF COL_LENGTH(N'dbo.T_DetalleCotizacion', N'CantidadBase') IS NULL
    ALTER TABLE dbo.T_DetalleCotizacion ADD CantidadBase DECIMAL(18,4) NULL;
GO
UPDATE dbo.T_DetalleCotizacion
SET CantidadBase = Cantidad
WHERE CantidadBase IS NULL;
GO
UPDATE d
SET IdPresentacion = pp.IdPresentacion,
    NombrePresentacion = COALESCE(NULLIF(LTRIM(RTRIM(d.UnidadMedida)), N''), pp.Nombre),
    FactorPresentacion = ISNULL(d.FactorPresentacion, 1)
FROM dbo.T_DetalleCotizacion d
LEFT JOIN dbo.T_ProductoPresentaciones pp
    ON pp.TenantId = d.TenantId
   AND pp.IdProducto = d.IdProducto
   AND pp.EsBase = 1
WHERE d.IdPresentacion IS NULL;
GO
ALTER TABLE dbo.T_DetalleCotizacion ALTER COLUMN Cantidad DECIMAL(18,4) NOT NULL;
ALTER TABLE dbo.T_DetalleCotizacion ALTER COLUMN CantidadBase DECIMAL(18,4) NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_DetalleCotizacion_Presentacion')
BEGIN
    ALTER TABLE dbo.T_DetalleCotizacion WITH CHECK
    ADD CONSTRAINT FK_T_DetalleCotizacion_Presentacion
        FOREIGN KEY (IdPresentacion) REFERENCES dbo.T_ProductoPresentaciones(IdPresentacion);
END;
GO
IF COL_LENGTH(N'dbo.T_NotaCreditoDetalle', N'IdPresentacion') IS NULL
    ALTER TABLE dbo.T_NotaCreditoDetalle ADD IdPresentacion INT NULL;
IF COL_LENGTH(N'dbo.T_NotaCreditoDetalle', N'NombrePresentacion') IS NULL
    ALTER TABLE dbo.T_NotaCreditoDetalle ADD NombrePresentacion NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.T_NotaCreditoDetalle', N'FactorPresentacion') IS NULL
    ALTER TABLE dbo.T_NotaCreditoDetalle ADD FactorPresentacion DECIMAL(18,6) NULL;
IF COL_LENGTH(N'dbo.T_NotaCreditoDetalle', N'CantidadBase') IS NULL
    ALTER TABLE dbo.T_NotaCreditoDetalle ADD CantidadBase DECIMAL(18,4) NULL;
GO
UPDATE dbo.T_NotaCreditoDetalle
SET CantidadBase = Cantidad
WHERE CantidadBase IS NULL;
GO
UPDATE d
SET IdPresentacion = pp.IdPresentacion,
    NombrePresentacion = COALESCE(NULLIF(LTRIM(RTRIM(d.UnidadMedida)), N''), pp.Nombre),
    FactorPresentacion = ISNULL(d.FactorPresentacion, 1)
FROM dbo.T_NotaCreditoDetalle d
LEFT JOIN dbo.T_ProductoPresentaciones pp
    ON pp.TenantId = d.TenantId
   AND pp.IdProducto = d.IdProducto
   AND pp.EsBase = 1
WHERE d.IdPresentacion IS NULL;
GO
ALTER TABLE dbo.T_NotaCreditoDetalle ALTER COLUMN Cantidad DECIMAL(18,4) NOT NULL;
ALTER TABLE dbo.T_NotaCreditoDetalle ALTER COLUMN CantidadBase DECIMAL(18,4) NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_NotaCreditoDetalle_Presentacion')
BEGIN
    ALTER TABLE dbo.T_NotaCreditoDetalle WITH CHECK
    ADD CONSTRAINT FK_T_NotaCreditoDetalle_Presentacion
        FOREIGN KEY (IdPresentacion) REFERENCES dbo.T_ProductoPresentaciones(IdPresentacion);
END;
GO
ALTER TABLE dbo.T_DetalleEntradasInventario ALTER COLUMN Cantidad DECIMAL(18,4) NOT NULL;
ALTER TABLE dbo.T_DetalleSalidasInventario ALTER COLUMN Cantidad DECIMAL(18,4) NOT NULL;
GO
