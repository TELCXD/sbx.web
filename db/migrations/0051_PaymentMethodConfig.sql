SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.T_MetodoPagoConfig', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_MetodoPagoConfig
    (
        TenantId INT NOT NULL,
        IdMetodoPago INT NOT NULL,
        Activo BIT NOT NULL CONSTRAINT DF_T_MetodoPagoConfig_Activo DEFAULT (1),
        UpdateDate DATETIME2(7) NULL,
        IdUserAction INT NULL,
        CONSTRAINT PK_T_MetodoPagoConfig PRIMARY KEY CLUSTERED (TenantId, IdMetodoPago),
        CONSTRAINT FK_T_MetodoPagoConfig_Tenant FOREIGN KEY (TenantId) REFERENCES dbo.T_Tenant(TenantId),
        CONSTRAINT FK_T_MetodoPagoConfig_Metodo FOREIGN KEY (IdMetodoPago) REFERENCES dbo.T_MetodoPago(IdMetodoPago)
    );
END;
GO
