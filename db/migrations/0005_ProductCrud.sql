SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.T_Productos', N'Activo') IS NULL
BEGIN
    ALTER TABLE dbo.T_Productos ADD Activo BIT NULL;
END
GO

UPDATE dbo.T_Productos
SET Activo = 1
WHERE Activo IS NULL;
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.T_Productos') AND name = N'Activo' AND is_nullable = 1)
BEGIN
    ALTER TABLE dbo.T_Productos ALTER COLUMN Activo BIT NOT NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE name = N'DF_T_Productos_Activo')
BEGIN
    ALTER TABLE dbo.T_Productos ADD CONSTRAINT DF_T_Productos_Activo DEFAULT 1 FOR Activo;
END
GO

IF COL_LENGTH(N'dbo.T_Productos', N'DeletedAt') IS NULL
BEGIN
    ALTER TABLE dbo.T_Productos ADD DeletedAt DATETIME2(7) NULL;
END
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.T_Productos') AND name = N'UX_Productos_SKU')
BEGIN
    DROP INDEX UX_Productos_SKU ON dbo.T_Productos;
END
GO

CREATE UNIQUE NONCLUSTERED INDEX UX_Productos_SKU
ON dbo.T_Productos(Sku)
WHERE Sku IS NOT NULL AND Activo = 1;
GO

IF EXISTS (SELECT 1 FROM sys.indexes WHERE object_id = OBJECT_ID(N'dbo.T_Productos') AND name = N'UX_Productos_CodigoBarras')
BEGIN
    DROP INDEX UX_Productos_CodigoBarras ON dbo.T_Productos;
END
GO

CREATE UNIQUE NONCLUSTERED INDEX UX_Productos_CodigoBarras
ON dbo.T_Productos(CodigoBarras)
WHERE CodigoBarras IS NOT NULL AND Activo = 1;
GO
