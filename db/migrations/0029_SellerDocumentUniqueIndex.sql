SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_Vendedor_Estado'
      AND object_id = OBJECT_ID(N'dbo.T_Vendedor')
)
BEGIN
    CREATE INDEX IX_T_Vendedor_Estado
    ON dbo.T_Vendedor (TenantId, Estado, Nombre, Apellido);
END;
GO
