SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.T_DetalleVenta_Suspendidas', N'CodigoLote') IS NULL
BEGIN
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas
        ADD CodigoLote NVARCHAR(40) NULL;
END;
GO

IF COL_LENGTH(N'dbo.T_DetalleVenta_Suspendidas', N'FechaVencimiento') IS NULL
BEGIN
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas
        ADD FechaVencimiento DATE NULL;
END;
GO
