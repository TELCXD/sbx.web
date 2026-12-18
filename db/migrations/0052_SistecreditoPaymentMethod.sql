SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (
    SELECT 1
    FROM dbo.T_MetodoPago
    WHERE Codigo = N'SC' OR Nombre = N'Sistecredito'
)
BEGIN
    INSERT INTO dbo.T_MetodoPago
        (Codigo, Nombre, RequiereReferencia, PermiteVuelto, TieneComision, PorcentajeComision, Activo)
    VALUES
        (N'SC', N'Sistecredito', 1, 0, 1, 0, 1);
END;
GO

IF COL_LENGTH(N'dbo.T_AperturaCierreCaja', N'PagosEnSistecredito') IS NULL
BEGIN
    ALTER TABLE dbo.T_AperturaCierreCaja
        ADD PagosEnSistecredito DECIMAL(10, 2) NULL;
END;
GO
