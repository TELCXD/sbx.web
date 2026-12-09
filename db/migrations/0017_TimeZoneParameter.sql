IF NOT EXISTS
(
    SELECT 1
    FROM dbo.T_Parametros
    WHERE Nombre = N'Zona horaria'
)
BEGIN
    INSERT INTO dbo.T_Parametros (TenantId, Nombre, Value)
    SELECT t.TenantId, N'Zona horaria', N'America/Bogota'
    FROM dbo.T_Tenant t
    WHERE NOT EXISTS
    (
        SELECT 1
        FROM dbo.T_Parametros p
        WHERE p.TenantId = t.TenantId
          AND p.Nombre = N'Zona horaria'
    );
END;
GO

UPDATE dbo.T_AperturaCierreCaja
SET FechaHoraApertura = DATEADD(HOUR, -5, FechaHoraApertura)
WHERE FechaHoraApertura IS NOT NULL;
GO

UPDATE dbo.T_AperturaCierreCaja
SET FechaHoraCierre = DATEADD(HOUR, -5, FechaHoraCierre)
WHERE FechaHoraCierre IS NOT NULL;
GO

UPDATE dbo.T_EntradasInventario
SET CreationDate = DATEADD(HOUR, -5, CreationDate)
WHERE CreationDate IS NOT NULL;
GO

UPDATE dbo.T_DetalleEntradasInventario
SET CreationDate = DATEADD(HOUR, -5, CreationDate)
WHERE CreationDate IS NOT NULL;
GO

UPDATE s
SET CreationDate = DATEADD(HOUR, -5, CreationDate),
    UpdateDate = DATEADD(HOUR, -5, UpdateDate)
FROM dbo.T_SalidasInventario s
INNER JOIN dbo.T_TipoSalida t ON t.IdTipoSalida = s.IdTipoSalida
WHERE t.Nombre = N'Ajuste negativo'
  AND (s.CreationDate IS NOT NULL OR s.UpdateDate IS NOT NULL);
GO

UPDATE d
SET CreationDate = DATEADD(HOUR, -5, d.CreationDate),
    UpdateDate = DATEADD(HOUR, -5, d.UpdateDate)
FROM dbo.T_DetalleSalidasInventario d
INNER JOIN dbo.T_SalidasInventario s ON s.IdSalidasInventario = d.IdSalidasInventario
INNER JOIN dbo.T_TipoSalida t ON t.IdTipoSalida = s.IdTipoSalida
WHERE t.Nombre = N'Ajuste negativo'
  AND (d.CreationDate IS NOT NULL OR d.UpdateDate IS NOT NULL);
GO
