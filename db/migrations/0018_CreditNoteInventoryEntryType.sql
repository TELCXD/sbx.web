IF NOT EXISTS (SELECT 1 FROM dbo.T_TipoEntrada WHERE Nombre = N'Nota crédito')
BEGIN
    INSERT INTO dbo.T_TipoEntrada (Nombre)
    VALUES (N'Nota crédito');
END;
GO
