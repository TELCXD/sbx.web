IF COL_LENGTH(N'dbo.T_DetalleVenta', N'Descuento') IS NOT NULL
BEGIN
    EXEC sys.sp_rename N'dbo.T_DetalleVenta.Descuento', N'DescuentoPctOld', N'COLUMN';
END
GO

IF COL_LENGTH(N'dbo.T_DetalleVenta', N'DescuentoPctOld') IS NOT NULL
   AND COL_LENGTH(N'dbo.T_DetalleVenta', N'Descuento') IS NULL
BEGIN
    ALTER TABLE dbo.T_DetalleVenta ADD Descuento DECIMAL(18,2) NULL;
END
GO

IF COL_LENGTH(N'dbo.T_DetalleVenta', N'DescuentoPctOld') IS NOT NULL
   AND COL_LENGTH(N'dbo.T_DetalleVenta', N'Descuento') IS NOT NULL
BEGIN
    UPDATE dbo.T_DetalleVenta
    SET Descuento = ROUND(ISNULL(PrecioUnitario, 0) * ISNULL(Cantidad, 0) * ISNULL(DescuentoPctOld, 0) / 100.0, 2)
    WHERE Descuento IS NULL;
END
GO

IF COL_LENGTH(N'dbo.T_DetalleVenta', N'Descuento') IS NOT NULL
BEGIN
    UPDATE dbo.T_DetalleVenta SET Descuento = 0 WHERE Descuento IS NULL;
    ALTER TABLE dbo.T_DetalleVenta ALTER COLUMN Descuento DECIMAL(18,2) NOT NULL;
END
GO

IF COL_LENGTH(N'dbo.T_DetalleVenta', N'DescuentoPctOld') IS NOT NULL
BEGIN
    DECLARE @dcName sysname;
    SELECT @dcName = dc.name
    FROM sys.default_constraints dc
    INNER JOIN sys.columns c ON c.default_object_id = dc.object_id
    WHERE dc.parent_object_id = OBJECT_ID(N'dbo.T_DetalleVenta')
      AND c.name = N'DescuentoPctOld';

    IF @dcName IS NOT NULL
        EXEC(N'ALTER TABLE dbo.T_DetalleVenta DROP CONSTRAINT [' + @dcName + ']');

    ALTER TABLE dbo.T_DetalleVenta DROP COLUMN DescuentoPctOld;
END
GO
