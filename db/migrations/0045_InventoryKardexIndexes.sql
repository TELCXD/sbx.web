SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET XACT_ABORT ON;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_DetalleEntradasInventario_Tenant_Producto'
      AND object_id = OBJECT_ID(N'dbo.T_DetalleEntradasInventario')
)
BEGIN
    CREATE INDEX IX_T_DetalleEntradasInventario_Tenant_Producto
    ON dbo.T_DetalleEntradasInventario (TenantId, IdProducto, IdEntradasInventario);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_DetalleEntradasInventario_Tenant_Entrada'
      AND object_id = OBJECT_ID(N'dbo.T_DetalleEntradasInventario')
)
BEGIN
    CREATE INDEX IX_T_DetalleEntradasInventario_Tenant_Entrada
    ON dbo.T_DetalleEntradasInventario (TenantId, IdEntradasInventario);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_DetalleSalidasInventario_Tenant_Producto'
      AND object_id = OBJECT_ID(N'dbo.T_DetalleSalidasInventario')
)
BEGIN
    CREATE INDEX IX_T_DetalleSalidasInventario_Tenant_Producto
    ON dbo.T_DetalleSalidasInventario (TenantId, IdProducto, IdSalidasInventario);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_DetalleSalidasInventario_Tenant_Salida'
      AND object_id = OBJECT_ID(N'dbo.T_DetalleSalidasInventario')
)
BEGIN
    CREATE INDEX IX_T_DetalleSalidasInventario_Tenant_Salida
    ON dbo.T_DetalleSalidasInventario (TenantId, IdSalidasInventario);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_EntradasInventario_Tenant_Tienda_Fecha'
      AND object_id = OBJECT_ID(N'dbo.T_EntradasInventario')
)
BEGIN
    CREATE INDEX IX_T_EntradasInventario_Tenant_Tienda_Fecha
    ON dbo.T_EntradasInventario (TenantId, IdTienda, CreationDate);
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_SalidasInventario_Tenant_Tienda_Fecha'
      AND object_id = OBJECT_ID(N'dbo.T_SalidasInventario')
)
BEGIN
    CREATE INDEX IX_T_SalidasInventario_Tenant_Tienda_Fecha
    ON dbo.T_SalidasInventario (TenantId, IdTienda, CreationDate);
END;
GO
