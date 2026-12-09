SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_Proveedores_Telefono'
      AND object_id = OBJECT_ID(N'dbo.T_Proveedores')
)
BEGIN
    DROP INDEX UIX_Tenant_T_Proveedores_Telefono ON dbo.T_Proveedores;
END;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_Proveedores_Telefono'
      AND object_id = OBJECT_ID(N'dbo.T_Proveedores')
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Proveedores_Telefono
    ON dbo.T_Proveedores(TenantId, Telefono)
    WHERE Telefono IS NOT NULL;
END;
GO
