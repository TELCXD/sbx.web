SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_Cliente_Telefono'
      AND object_id = OBJECT_ID(N'dbo.T_Cliente')
)
BEGIN
    DROP INDEX UIX_Tenant_T_Cliente_Telefono ON dbo.T_Cliente;
END;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_Cliente_Telefono'
      AND object_id = OBJECT_ID(N'dbo.T_Cliente')
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Cliente_Telefono
    ON dbo.T_Cliente(TenantId, Telefono)
    WHERE Telefono IS NOT NULL;
END;
GO
