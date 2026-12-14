-- Reutiliza el parámetro heredado "Buscar en venta por" para elegir el modo
-- inicial del buscador de productos en Ventas.
-- Valores soportados: N'Nombre' y N'Código de barras'.

UPDATE dbo.T_Parametros
SET Value = N'Nombre'
WHERE Nombre = N'Buscar en venta por'
  AND Value NOT IN (N'Nombre', N'Código de barras');
GO

INSERT INTO dbo.T_Parametros (TenantId, Nombre, Value)
SELECT t.TenantId, N'Buscar en venta por', N'Nombre'
FROM dbo.T_Tenant t
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.T_Parametros p
    WHERE p.TenantId = t.TenantId
      AND p.Nombre = N'Buscar en venta por'
);
GO
