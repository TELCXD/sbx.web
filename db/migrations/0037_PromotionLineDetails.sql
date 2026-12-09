SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.T_DetalleVenta', N'TipoPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta ADD TipoPromocion NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta', N'ValorPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta ADD ValorPromocion DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta', N'FinPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta ADD FinPromocion DATE NULL;
GO

IF COL_LENGTH(N'dbo.T_DetalleVenta_Suspendidas', N'TipoPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas ADD TipoPromocion NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta_Suspendidas', N'ValorPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas ADD ValorPromocion DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.T_DetalleVenta_Suspendidas', N'FinPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleVenta_Suspendidas ADD FinPromocion DATE NULL;
GO

IF COL_LENGTH(N'dbo.T_DetalleCotizacion', N'TipoPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleCotizacion ADD TipoPromocion NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.T_DetalleCotizacion', N'ValorPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleCotizacion ADD ValorPromocion DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.T_DetalleCotizacion', N'FinPromocion') IS NULL
    ALTER TABLE dbo.T_DetalleCotizacion ADD FinPromocion DATE NULL;
GO

IF COL_LENGTH(N'dbo.T_NotaCreditoDetalle', N'TipoPromocion') IS NULL
    ALTER TABLE dbo.T_NotaCreditoDetalle ADD TipoPromocion NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.T_NotaCreditoDetalle', N'ValorPromocion') IS NULL
    ALTER TABLE dbo.T_NotaCreditoDetalle ADD ValorPromocion DECIMAL(18,4) NULL;
IF COL_LENGTH(N'dbo.T_NotaCreditoDetalle', N'FinPromocion') IS NULL
    ALTER TABLE dbo.T_NotaCreditoDetalle ADD FinPromocion DATE NULL;
GO
