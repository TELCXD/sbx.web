SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET XACT_ABORT ON;
GO

IF COL_LENGTH(N'dbo.T_ProductoPresentaciones', N'CodigoInterno') IS NULL
    ALTER TABLE dbo.T_ProductoPresentaciones ADD CodigoInterno NVARCHAR(50) NULL;
GO
IF COL_LENGTH(N'dbo.T_ProductoPresentaciones', N'PrecioPromocional') IS NULL
    ALTER TABLE dbo.T_ProductoPresentaciones ADD PrecioPromocional DECIMAL(10, 2) NULL;
GO
IF COL_LENGTH(N'dbo.T_ProductoPresentaciones', N'PromocionInicio') IS NULL
    ALTER TABLE dbo.T_ProductoPresentaciones ADD PromocionInicio DATE NULL;
GO
IF COL_LENGTH(N'dbo.T_ProductoPresentaciones', N'PromocionFin') IS NULL
    ALTER TABLE dbo.T_ProductoPresentaciones ADD PromocionFin DATE NULL;
GO
IF COL_LENGTH(N'dbo.T_ProductoPresentaciones', N'EsPrincipal') IS NULL
    ALTER TABLE dbo.T_ProductoPresentaciones
        ADD EsPrincipal BIT NOT NULL CONSTRAINT DF_T_ProductoPresentaciones_EsPrincipal DEFAULT (0);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_T_ProductoPresentaciones_PrecioPromocional'
      AND parent_object_id = OBJECT_ID(N'dbo.T_ProductoPresentaciones')
)
BEGIN
    ALTER TABLE dbo.T_ProductoPresentaciones WITH CHECK
    ADD CONSTRAINT CK_T_ProductoPresentaciones_PrecioPromocional
        CHECK (PrecioPromocional IS NULL OR PrecioPromocional >= 0);
END;
GO
IF NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE name = N'CK_T_ProductoPresentaciones_PromocionFechas'
      AND parent_object_id = OBJECT_ID(N'dbo.T_ProductoPresentaciones')
)
BEGIN
    ALTER TABLE dbo.T_ProductoPresentaciones WITH CHECK
    ADD CONSTRAINT CK_T_ProductoPresentaciones_PromocionFechas
        CHECK (PromocionFin IS NULL OR PromocionInicio IS NULL OR PromocionFin >= PromocionInicio);
END;
GO

-- Una presentación principal por producto. Se elige la de mayor factor.
;WITH ranked AS
(
    SELECT
        IdPresentacion,
        ROW_NUMBER() OVER
        (
            PARTITION BY TenantId, IdProducto
            ORDER BY FactorBase DESC, EsBase DESC, Orden DESC, IdPresentacion DESC
        ) AS RowNumber
    FROM dbo.T_ProductoPresentaciones
)
UPDATE p
SET EsPrincipal = 1
FROM dbo.T_ProductoPresentaciones p
INNER JOIN ranked r ON r.IdPresentacion = p.IdPresentacion
WHERE r.RowNumber = 1
  AND NOT EXISTS (
      SELECT 1
      FROM dbo.T_ProductoPresentaciones currentPrincipal
      WHERE currentPrincipal.TenantId = p.TenantId
        AND currentPrincipal.IdProducto = p.IdProducto
        AND currentPrincipal.EsPrincipal = 1
  );
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_T_ProductoPresentaciones_Principal'
      AND object_id = OBJECT_ID(N'dbo.T_ProductoPresentaciones')
)
BEGIN
    CREATE UNIQUE INDEX UX_T_ProductoPresentaciones_Principal
    ON dbo.T_ProductoPresentaciones (TenantId, IdProducto)
    WHERE EsPrincipal = 1;
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_T_ProductoPresentaciones_CodigoInterno'
      AND object_id = OBJECT_ID(N'dbo.T_ProductoPresentaciones')
)
BEGIN
    CREATE UNIQUE INDEX UX_T_ProductoPresentaciones_CodigoInterno
    ON dbo.T_ProductoPresentaciones (TenantId, CodigoInterno)
    WHERE CodigoInterno IS NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_T_ProductoPresentaciones_BarrasTenant'
      AND object_id = OBJECT_ID(N'dbo.T_ProductoPresentaciones')
)
AND NOT EXISTS (
    SELECT 1
    FROM dbo.T_ProductoPresentaciones
    WHERE CodigoBarras IS NOT NULL
    GROUP BY TenantId, CodigoBarras
    HAVING COUNT(*) > 1
)
BEGIN
    CREATE UNIQUE INDEX UX_T_ProductoPresentaciones_BarrasTenant
    ON dbo.T_ProductoPresentaciones (TenantId, CodigoBarras)
    WHERE CodigoBarras IS NOT NULL;
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_ProductoPresentaciones_ProductoActivo'
      AND object_id = OBJECT_ID(N'dbo.T_ProductoPresentaciones')
)
BEGIN
    CREATE INDEX IX_T_ProductoPresentaciones_ProductoActivo
    ON dbo.T_ProductoPresentaciones (TenantId, IdProducto, Activo, Orden);
END;
GO
