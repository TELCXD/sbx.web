SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.T_Cotizacion', N'Prefijo') IS NULL
BEGIN
    ALTER TABLE dbo.T_Cotizacion ADD Prefijo NVARCHAR(5) NULL;
END;
GO

IF COL_LENGTH(N'dbo.T_Cotizacion', N'Consecutivo') IS NULL
BEGIN
    ALTER TABLE dbo.T_Cotizacion ADD Consecutivo BIGINT NULL;
END;
GO

IF NOT EXISTS (SELECT 1 FROM dbo.T_TipoDocumentoRangoNumeracion WHERE Id_TipoDocumentoRangoNumeracion = 20)
BEGIN
    INSERT INTO dbo.T_TipoDocumentoRangoNumeracion (Id_TipoDocumentoRangoNumeracion, Nombre)
    VALUES (20, N'20=Cotización');
END;
GO

INSERT INTO dbo.T_RangoNumeracion
    (IdRangoDIAN, Id_TipoDocumentoRangoNumeracion, Prefijo, NumeroDesde, NumeroHasta,
     NumeroResolucion, ClaveTecnica, FechaExpedicion, FechaVencimiento, Vencido, Active, EnUso,
     DocElectronico, CreationDate, UpdateDate, IdUserAction, IdTienda, Consecutivo, TenantId)
SELECT NULL, 20, N'COT', 1, 999999999,
       N'', N'', NULL, NULL, 0, 1, 1,
       0, SYSUTCDATETIME(), NULL, 1, t.IdTienda, 0, t.TenantId
FROM dbo.T_Tienda t
WHERE NOT EXISTS
(
    SELECT 1
    FROM dbo.T_RangoNumeracion r
    WHERE r.TenantId = t.TenantId
      AND r.IdTienda = t.IdTienda
      AND r.Id_TipoDocumentoRangoNumeracion = 20
);
GO

UPDATE dbo.T_Cotizacion
SET Prefijo = ISNULL(Prefijo, N'COT'),
    Consecutivo = ISNULL(Consecutivo, IdCotizacion)
WHERE Prefijo IS NULL OR Consecutivo IS NULL;
GO

UPDATE r
SET Consecutivo = ISNULL(x.MaxConsecutivo, r.Consecutivo)
FROM dbo.T_RangoNumeracion r
OUTER APPLY
(
    SELECT MAX(c.Consecutivo) AS MaxConsecutivo
    FROM dbo.T_Cotizacion c
    WHERE c.TenantId = r.TenantId
      AND c.IdTienda = r.IdTienda
      AND c.Prefijo = r.Prefijo
) x
WHERE r.Id_TipoDocumentoRangoNumeracion = 20;
GO

IF NOT EXISTS
(
    SELECT 1
    FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_Cotizacion_Consecutivo'
      AND object_id = OBJECT_ID(N'dbo.T_Cotizacion')
)
BEGIN
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Cotizacion_Consecutivo
    ON dbo.T_Cotizacion(TenantId, IdTienda, Prefijo, Consecutivo)
    WHERE Prefijo IS NOT NULL AND Consecutivo IS NOT NULL;
END;
GO
