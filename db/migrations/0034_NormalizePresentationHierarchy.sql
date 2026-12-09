SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET XACT_ABORT ON;
GO

-- La jerarquía anterior dejaba la unidad base como raíz y las presentaciones
-- mayores como hijas. Se normaliza para que la presentación de mayor factor
-- sea la raíz y las menores queden contenidas dentro de ella.
--
-- Primero se limpian los principales para evitar conflictos con el índice
-- único filtrado UX_T_ProductoPresentaciones_Principal.
UPDATE dbo.T_ProductoPresentaciones
SET EsPrincipal = 0,
    UpdateDate = SYSUTCDATETIME()
WHERE EsPrincipal = 1;
GO

;WITH ordered AS
(
    SELECT
        IdPresentacion,
        TenantId,
        IdProducto,
        FactorBase,
        ROW_NUMBER() OVER
        (
            PARTITION BY TenantId, IdProducto
            ORDER BY FactorBase DESC, EsBase ASC, IdPresentacion DESC
        ) AS RowNumber
    FROM dbo.T_ProductoPresentaciones
    WHERE Activo = 1
)
UPDATE currentPresentation
SET IdPresentacionPadre = parentPresentation.IdPresentacion,
    CantidadEnPadre = CASE
        WHEN parentPresentation.IdPresentacion IS NULL THEN NULL
        WHEN currentPresentation.FactorBase <= 0 THEN NULL
        ELSE CAST(parentPresentation.FactorBase / currentPresentation.FactorBase AS DECIMAL(18, 6))
    END,
    UpdateDate = SYSUTCDATETIME()
FROM dbo.T_ProductoPresentaciones currentPresentation
INNER JOIN ordered currentRow
    ON currentRow.IdPresentacion = currentPresentation.IdPresentacion
LEFT JOIN ordered parentRow
    ON parentRow.TenantId = currentRow.TenantId
   AND parentRow.IdProducto = currentRow.IdProducto
   AND parentRow.RowNumber = currentRow.RowNumber - 1
LEFT JOIN dbo.T_ProductoPresentaciones parentPresentation
    ON parentPresentation.IdPresentacion = parentRow.IdPresentacion;
GO

;WITH ranked AS
(
    SELECT
        IdPresentacion,
        ROW_NUMBER() OVER
        (
            PARTITION BY TenantId, IdProducto
            ORDER BY FactorBase DESC, EsBase ASC, IdPresentacion DESC
        ) AS RowNumber
    FROM dbo.T_ProductoPresentaciones
    WHERE Activo = 1
)
UPDATE presentation
SET EsPrincipal = 1,
    UpdateDate = SYSUTCDATETIME()
FROM dbo.T_ProductoPresentaciones presentation
INNER JOIN ranked
    ON ranked.IdPresentacion = presentation.IdPresentacion
WHERE ranked.RowNumber = 1;
GO
