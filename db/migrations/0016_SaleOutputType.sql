IF NOT EXISTS (SELECT 1 FROM dbo.T_TipoSalida WHERE Nombre = N'Venta')
BEGIN
    INSERT INTO dbo.T_TipoSalida (Nombre)
    VALUES (N'Venta');
END;
GO
