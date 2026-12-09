SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
IF COL_LENGTH(N'dbo.T_DetalleEntradasInventario', N'IdPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleEntradasInventario ADD IdPresentacion INT NULL;
IF COL_LENGTH(N'dbo.T_DetalleEntradasInventario', N'NombrePresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleEntradasInventario ADD NombrePresentacion NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.T_DetalleEntradasInventario', N'FactorPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleEntradasInventario ADD FactorPresentacion DECIMAL(18,6) NULL;
IF COL_LENGTH(N'dbo.T_DetalleEntradasInventario', N'CantidadPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleEntradasInventario ADD CantidadPresentacion DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.T_DetalleEntradasInventario', N'CantidadBase') IS NULL
    ALTER TABLE dbo.T_DetalleEntradasInventario ADD CantidadBase DECIMAL(18,4) NULL;
GO
UPDATE d SET CantidadBase = Cantidad, CantidadPresentacion = Cantidad, FactorPresentacion = 1
FROM dbo.T_DetalleEntradasInventario d
WHERE d.CantidadBase IS NULL;
GO
UPDATE d
SET IdPresentacion = pp.IdPresentacion,
    NombrePresentacion = COALESCE(pp.Nombre, N'Unidad')
FROM dbo.T_DetalleEntradasInventario d
LEFT JOIN dbo.T_ProductoPresentaciones pp
    ON pp.TenantId = d.TenantId
   AND pp.IdProducto = d.IdProducto
   AND pp.EsBase = 1
WHERE d.IdPresentacion IS NULL;
GO
ALTER TABLE dbo.T_DetalleEntradasInventario ALTER COLUMN CantidadBase DECIMAL(18,4) NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_DetalleEntradasInventario_Presentacion')
    ALTER TABLE dbo.T_DetalleEntradasInventario WITH CHECK
    ADD CONSTRAINT FK_T_DetalleEntradasInventario_Presentacion
        FOREIGN KEY (IdPresentacion) REFERENCES dbo.T_ProductoPresentaciones(IdPresentacion);
GO
IF COL_LENGTH(N'dbo.T_DetalleSalidasInventario', N'IdPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleSalidasInventario ADD IdPresentacion INT NULL;
IF COL_LENGTH(N'dbo.T_DetalleSalidasInventario', N'NombrePresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleSalidasInventario ADD NombrePresentacion NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.T_DetalleSalidasInventario', N'FactorPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleSalidasInventario ADD FactorPresentacion DECIMAL(18,6) NULL;
IF COL_LENGTH(N'dbo.T_DetalleSalidasInventario', N'CantidadPresentacion') IS NULL
    ALTER TABLE dbo.T_DetalleSalidasInventario ADD CantidadPresentacion DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.T_DetalleSalidasInventario', N'CantidadBase') IS NULL
    ALTER TABLE dbo.T_DetalleSalidasInventario ADD CantidadBase DECIMAL(18,4) NULL;
GO
UPDATE d SET CantidadBase = Cantidad, CantidadPresentacion = Cantidad, FactorPresentacion = 1
FROM dbo.T_DetalleSalidasInventario d
WHERE d.CantidadBase IS NULL;
GO
UPDATE d
SET IdPresentacion = pp.IdPresentacion,
    NombrePresentacion = COALESCE(pp.Nombre, N'Unidad')
FROM dbo.T_DetalleSalidasInventario d
LEFT JOIN dbo.T_ProductoPresentaciones pp
    ON pp.TenantId = d.TenantId
   AND pp.IdProducto = d.IdProducto
   AND pp.EsBase = 1
WHERE d.IdPresentacion IS NULL;
GO
ALTER TABLE dbo.T_DetalleSalidasInventario ALTER COLUMN CantidadBase DECIMAL(18,4) NOT NULL;
GO
IF NOT EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_DetalleSalidasInventario_Presentacion')
    ALTER TABLE dbo.T_DetalleSalidasInventario WITH CHECK
    ADD CONSTRAINT FK_T_DetalleSalidasInventario_Presentacion
        FOREIGN KEY (IdPresentacion) REFERENCES dbo.T_ProductoPresentaciones(IdPresentacion);
GO
