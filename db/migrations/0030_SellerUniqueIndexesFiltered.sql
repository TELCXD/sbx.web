SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

-- El índice de documento creado en 0029 es redundante con el índice único existente.
IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_T_Vendedor_Documento'
      AND object_id = OBJECT_ID(N'dbo.T_Vendedor')
)
BEGIN
    DROP INDEX UX_T_Vendedor_Documento ON dbo.T_Vendedor;
END;
GO

-- Permitir varios vendedores sin teléfono, manteniendo unicidad cuando hay valor.
IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_Vendedor_Telefono'
      AND object_id = OBJECT_ID(N'dbo.T_Vendedor')
)
BEGIN
    DROP INDEX UIX_Tenant_T_Vendedor_Telefono ON dbo.T_Vendedor;
END;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_Vendedor_Telefono'
      AND object_id = OBJECT_ID(N'dbo.T_Vendedor')
)
BEGIN
    CREATE UNIQUE INDEX UIX_Tenant_T_Vendedor_Telefono
    ON dbo.T_Vendedor (TenantId, Telefono)
    WHERE Telefono IS NOT NULL;
END;
GO

-- Permitir varios vendedores sin documento, manteniendo unicidad cuando hay valor.
IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_Vendedor_Documento'
      AND object_id = OBJECT_ID(N'dbo.T_Vendedor')
)
BEGIN
    DROP INDEX UIX_Tenant_T_Vendedor_Documento ON dbo.T_Vendedor;
END;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_Vendedor_Documento'
      AND object_id = OBJECT_ID(N'dbo.T_Vendedor')
)
BEGIN
    CREATE UNIQUE INDEX UIX_Tenant_T_Vendedor_Documento
    ON dbo.T_Vendedor (TenantId, NumeroDocumento)
    WHERE NumeroDocumento IS NOT NULL;
END;
GO
