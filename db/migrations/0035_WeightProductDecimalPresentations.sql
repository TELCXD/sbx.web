SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET XACT_ABORT ON;
GO

-- Los productos por peso deben permitir cantidades decimales en todas sus
-- presentaciones: kilogramos, gramos, libras, etc.
UPDATE presentation
SET PermiteCantidadDecimal = 1,
    UpdateDate = SYSUTCDATETIME()
FROM dbo.T_ProductoPresentaciones presentation
INNER JOIN dbo.T_Productos product
    ON product.TenantId = presentation.TenantId
   AND product.IdProducto = presentation.IdProducto
WHERE product.TipoVenta = N'PESO'
  AND presentation.PermiteCantidadDecimal = 0;
GO
