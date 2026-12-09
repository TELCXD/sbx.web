-- Corrección puntual del producto 29.
-- Producto: Panal huevo.
-- Unidad base de inventario: Huevo (factor 1, precio 800).
-- Presentación principal: Panal (factor 30, precio 12.000).
-- Stock: 5 Panales = 150 Huevos.
--
-- Este script no forma parte de las migraciones generales y se ejecuta una sola vez.

SET NOCOUNT ON;
SET XACT_ABORT ON;
SET QUOTED_IDENTIFIER ON;
SET ANSI_NULLS ON;
SET ANSI_PADDING ON;
SET ANSI_WARNINGS ON;
SET ARITHABORT ON;
SET CONCAT_NULL_YIELDS_NULL ON;
SET NUMERIC_ROUNDABORT OFF;

DECLARE @TenantId INT = 1;
DECLARE @IdProducto INT = 29;
DECLARE @IdPresentacionBase INT;
DECLARE @IdPresentacionPanal INT;
DECLARE @IdTienda INT = 1;
DECLARE @IdEntradaValida INT = 38;
DECLARE @IdEntradaDuplicada INT = 39;

BEGIN TRANSACTION;

-- 1. Datos del producto.
UPDATE dbo.T_Productos
SET Nombre = N'Panal huevo',
    PrecioBase = 800.00,
    UpdateDate = SYSUTCDATETIME(),
    IdUserAction = 1
WHERE TenantId = @TenantId
  AND IdProducto = @IdProducto;

-- 2. Presentación base: Huevo.
SELECT TOP (1) @IdPresentacionBase = IdPresentacion
FROM dbo.T_ProductoPresentaciones
WHERE TenantId = @TenantId
  AND IdProducto = @IdProducto
  AND EsBase = 1
ORDER BY IdPresentacion;

IF @IdPresentacionBase IS NULL
BEGIN
    THROW 51000, 'No se encontró la presentación base del producto 29.', 1;
END;

UPDATE dbo.T_ProductoPresentaciones
SET Nombre = N'Huevo',
    IdPresentacionPadre = NULL,
    CantidadEnPadre = NULL,
    FactorBase = 1,
    PrecioVenta = 800.00,
    EsBase = 1,
    Activo = 1,
    Orden = 0,
    UpdateDate = SYSUTCDATETIME(),
    IdUserAction = 1
WHERE TenantId = @TenantId
  AND IdPresentacion = @IdPresentacionBase;

-- 3. Presentación principal: Panal de 30 Huevos.
SELECT TOP (1) @IdPresentacionPanal = IdPresentacion
FROM dbo.T_ProductoPresentaciones
WHERE TenantId = @TenantId
  AND IdProducto = @IdProducto
  AND IdPresentacion <> @IdPresentacionBase
ORDER BY IdPresentacion;

IF @IdPresentacionPanal IS NULL
BEGIN
    INSERT INTO dbo.T_ProductoPresentaciones
        (TenantId, IdProducto, IdPresentacionPadre, Nombre, CantidadEnPadre,
         FactorBase, PrecioVenta, CodigoBarras, PermiteCantidadDecimal, EsBase,
         Activo, Orden, CreationDate, IdUserAction)
    VALUES
        (@TenantId, @IdProducto, @IdPresentacionBase, N'Panal', 30,
         30, 12000.00, NULL, 0, 0,
         1, 1, SYSUTCDATETIME(), 1);

    SET @IdPresentacionPanal = SCOPE_IDENTITY();
END
ELSE
BEGIN
    UPDATE dbo.T_ProductoPresentaciones
    SET Nombre = N'Panal',
        IdPresentacionPadre = @IdPresentacionBase,
        CantidadEnPadre = 30,
        FactorBase = 30,
        PrecioVenta = 12000.00,
        EsBase = 0,
        Activo = 1,
        Orden = 1,
        UpdateDate = SYSUTCDATETIME(),
        IdUserAction = 1
    WHERE TenantId = @TenantId
      AND IdPresentacion = @IdPresentacionPanal;
END;

-- 4. Historial de inventario: la entrada válida representa 5 Panales = 150 Huevos.
UPDATE dbo.T_DetalleEntradasInventario
SET Cantidad = 150.00,
    CantidadBase = 150.00,
    IdPresentacion = @IdPresentacionPanal,
    NombrePresentacion = N'Panal',
    FactorPresentacion = 30,
    CantidadPresentacion = 5.00,
    UpdateDate = SYSUTCDATETIME(),
    IdUserAction = 1
WHERE TenantId = @TenantId
  AND IdEntradasInventario = @IdEntradaValida
  AND IdProducto = @IdProducto;

-- La entrada 39 fue un movimiento de prueba posterior al stock inicial.
-- Se elimina para que el historial coincida con los 5 Panales corregidos.
DELETE FROM dbo.T_DetalleEntradasInventario
WHERE TenantId = @TenantId
  AND IdEntradasInventario = @IdEntradaDuplicada
  AND IdProducto = @IdProducto;

DELETE FROM dbo.T_EntradasInventario
WHERE TenantId = @TenantId
  AND IdEntradasInventario = @IdEntradaDuplicada
  AND NOT EXISTS (
      SELECT 1
      FROM dbo.T_DetalleEntradasInventario d
      WHERE d.TenantId = @TenantId
        AND d.IdEntradasInventario = @IdEntradaDuplicada);

-- 5. Stock actual: 150 Huevos en un único lote.
DELETE FROM dbo.T_StockActual
WHERE TenantId = @TenantId
  AND IdProducto = @IdProducto
  AND IdTienda = @IdTienda;

INSERT INTO dbo.T_StockActual
    (TenantId, IdTienda, IdProducto, CodigoLote, FechaVencimiento, Cantidad, CostoUnitario)
VALUES
    (@TenantId, @IdTienda, @IdProducto, N'SIN-LOTE', '20991231', 150.00, 0.00);

COMMIT TRANSACTION;

-- Verificación.
SELECT IdProducto, Nombre, PrecioBase
FROM dbo.T_Productos
WHERE TenantId = @TenantId AND IdProducto = @IdProducto;

SELECT IdPresentacion, IdPresentacionPadre, Nombre, FactorBase, PrecioVenta, EsBase, Activo, Orden, CantidadEnPadre
FROM dbo.T_ProductoPresentaciones
WHERE TenantId = @TenantId AND IdProducto = @IdProducto
ORDER BY IdPresentacion;

SELECT IdEntradasInventario, IdProducto, Cantidad, CantidadBase, IdPresentacion,
       NombrePresentacion, FactorPresentacion, CantidadPresentacion
FROM dbo.T_DetalleEntradasInventario
WHERE TenantId = @TenantId AND IdProducto = @IdProducto;

SELECT IdTienda, IdProducto, CodigoLote, FechaVencimiento, Cantidad, CostoUnitario
FROM dbo.T_StockActual
WHERE TenantId = @TenantId AND IdProducto = @IdProducto;
