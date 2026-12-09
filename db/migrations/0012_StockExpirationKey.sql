IF OBJECT_ID(N'dbo.T_StockActual', N'U') IS NOT NULL
BEGIN
    DECLARE @PkName sysname;

    SELECT TOP (1) @PkName = name
    FROM sys.key_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.T_StockActual')
      AND type = N'PK';

    IF @PkName IS NOT NULL
    BEGIN
        DECLARE @DropPkSql nvarchar(max) =
            N'ALTER TABLE dbo.T_StockActual DROP CONSTRAINT ' + QUOTENAME(@PkName) + N';';
        EXEC sp_executesql @DropPkSql;
    END
END
GO

IF OBJECT_ID(N'dbo.T_StockActual', N'U') IS NOT NULL
   AND EXISTS (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.T_StockActual')
          AND name = N'UIX_Tenant_T_StockActual_Lote'
   )
    DROP INDEX UIX_Tenant_T_StockActual_Lote ON dbo.T_StockActual;
GO

IF OBJECT_ID(N'dbo.T_StockActual', N'U') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1
        FROM sys.key_constraints
        WHERE parent_object_id = OBJECT_ID(N'dbo.T_StockActual')
          AND type = N'PK'
   )
    ALTER TABLE dbo.T_StockActual ADD CONSTRAINT PK_T_StockActual
        PRIMARY KEY (TenantId, IdTienda, IdProducto, CodigoLote, FechaVencimiento);
GO

IF OBJECT_ID(N'dbo.T_StockActual', N'U') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1
        FROM sys.indexes
        WHERE object_id = OBJECT_ID(N'dbo.T_StockActual')
          AND name = N'UIX_Tenant_T_StockActual_Lote'
   )
    CREATE UNIQUE INDEX UIX_Tenant_T_StockActual_Lote
        ON dbo.T_StockActual (TenantId, IdTienda, IdProducto, CodigoLote, FechaVencimiento);
GO
