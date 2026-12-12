SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.TRG_Tenant_T_TipoCliente', N'TR') IS NOT NULL
    DROP TRIGGER dbo.TRG_Tenant_T_TipoCliente;
GO

IF EXISTS (SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_T_TipoCliente_T_Tenant')
    ALTER TABLE dbo.T_TipoCliente DROP CONSTRAINT FK_T_TipoCliente_T_Tenant;
GO

IF EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_TipoCliente_Nombre'
      AND object_id = OBJECT_ID(N'dbo.T_TipoCliente')
)
    DROP INDEX UIX_Tenant_T_TipoCliente_Nombre ON dbo.T_TipoCliente;
GO

-- Consolida tipos de cliente con el mismo nombre entre empresas.
;WITH Canon AS (
    SELECT Nombre, MIN(IdTipoCliente) AS IdCanon
    FROM dbo.T_TipoCliente
    WHERE Nombre IS NOT NULL
    GROUP BY Nombre
)
UPDATE c
SET c.IdTipoCliente = canon.IdCanon
FROM dbo.T_Cliente c
INNER JOIN dbo.T_TipoCliente tc ON tc.IdTipoCliente = c.IdTipoCliente
INNER JOIN Canon canon ON canon.Nombre = tc.Nombre
WHERE c.IdTipoCliente <> canon.IdCanon;
GO

;WITH Canon AS (
    SELECT Nombre, MIN(IdTipoCliente) AS IdCanon
    FROM dbo.T_TipoCliente
    WHERE Nombre IS NOT NULL
    GROUP BY Nombre
)
UPDATE lp
SET lp.IdTipoCliente = canon.IdCanon
FROM dbo.T_ListasPrecios lp
INNER JOIN dbo.T_TipoCliente tc ON tc.IdTipoCliente = lp.IdTipoCliente
INNER JOIN Canon canon ON canon.Nombre = tc.Nombre
WHERE lp.IdTipoCliente <> canon.IdCanon;
GO

;WITH Canon AS (
    SELECT Nombre, MIN(IdTipoCliente) AS IdCanon
    FROM dbo.T_TipoCliente
    WHERE Nombre IS NOT NULL
    GROUP BY Nombre
)
DELETE tc
FROM dbo.T_TipoCliente tc
INNER JOIN Canon canon ON canon.Nombre = tc.Nombre
WHERE tc.IdTipoCliente <> canon.IdCanon;
GO

-- Elimina estadísticas que dependan de TenantId antes de quitar la columna.
DECLARE @DropStats NVARCHAR(MAX) = N'';
SELECT @DropStats = @DropStats
    + N'DROP STATISTICS dbo.T_TipoCliente.' + QUOTENAME(st.name) + N';'
FROM sys.stats st
INNER JOIN sys.stats_columns sc
    ON sc.object_id = st.object_id
   AND sc.stats_id = st.stats_id
INNER JOIN sys.columns c
    ON c.object_id = sc.object_id
   AND c.column_id = sc.column_id
WHERE st.object_id = OBJECT_ID(N'dbo.T_TipoCliente')
  AND c.name = N'TenantId';

IF @DropStats <> N''
    EXEC sp_executesql @DropStats;
GO

IF EXISTS (
    SELECT 1
    FROM sys.default_constraints
    WHERE name = N'DF_T_TipoCliente_TenantId'
)
    ALTER TABLE dbo.T_TipoCliente DROP CONSTRAINT DF_T_TipoCliente_TenantId;
GO

IF COL_LENGTH(N'dbo.T_TipoCliente', N'TenantId') IS NOT NULL
    ALTER TABLE dbo.T_TipoCliente DROP COLUMN TenantId;
GO

IF NOT EXISTS (
    SELECT 1
    FROM sys.indexes
    WHERE name = N'UIX_T_TipoCliente_Nombre'
      AND object_id = OBJECT_ID(N'dbo.T_TipoCliente')
)
    CREATE UNIQUE NONCLUSTERED INDEX UIX_T_TipoCliente_Nombre
        ON dbo.T_TipoCliente(Nombre)
        WHERE Nombre IS NOT NULL;
GO
