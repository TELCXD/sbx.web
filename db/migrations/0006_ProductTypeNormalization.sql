SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

UPDATE dbo.T_Productos
SET TipoProducto = CASE
        WHEN TipoProducto IS NULL OR LTRIM(RTRIM(TipoProducto)) = N'' THEN N'Individual'
        WHEN LOWER(LTRIM(RTRIM(TipoProducto))) = N'individual' THEN N'Individual'
        WHEN LOWER(LTRIM(RTRIM(TipoProducto))) = N'grupo' THEN N'Grupo'
        ELSE N'Individual'
    END,
    UpdateDate = SYSUTCDATETIME(),
    IdUserAction = ISNULL(IdUserAction, 1)
WHERE TipoProducto IS NULL
   OR LOWER(LTRIM(RTRIM(TipoProducto))) NOT IN (N'individual', N'grupo');
GO

IF EXISTS (SELECT 1 FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.T_Productos') AND name = N'TipoProducto' AND is_nullable = 1)
BEGIN
    ALTER TABLE dbo.T_Productos ALTER COLUMN TipoProducto NVARCHAR(20) NOT NULL;
END
GO

IF NOT EXISTS (SELECT 1 FROM sys.default_constraints WHERE parent_object_id = OBJECT_ID(N'dbo.T_Productos') AND name = N'DF_T_Productos_TipoProducto')
BEGIN
    ALTER TABLE dbo.T_Productos ADD CONSTRAINT DF_T_Productos_TipoProducto DEFAULT N'Individual' FOR TipoProducto;
END
GO
