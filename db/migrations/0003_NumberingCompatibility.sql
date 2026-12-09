IF COL_LENGTH(N'dbo.T_RangoNumeracion', N'Consecutivo') IS NULL
BEGIN
    ALTER TABLE dbo.T_RangoNumeracion
    ADD Consecutivo BIGINT NOT NULL CONSTRAINT DF_T_RangoNumeracion_Consecutivo DEFAULT (0);
END
GO

UPDATE dbo.T_RangoNumeracion
SET Consecutivo = CASE WHEN NumeroDesde > 0 THEN NumeroDesde - 1 ELSE 0 END
WHERE Consecutivo = 0;
GO

IF EXISTS (
    SELECT 1
    FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.T_Ventas')
      AND name = N'Prefijo'
      AND max_length < 20
)
BEGIN
    ALTER TABLE dbo.T_Ventas ALTER COLUMN Prefijo NVARCHAR(10) NULL;
END
GO
