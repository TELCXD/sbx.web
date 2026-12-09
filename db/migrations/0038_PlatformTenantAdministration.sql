SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF COL_LENGTH(N'dbo.T_User', N'IsPlatformAdmin') IS NULL
    ALTER TABLE dbo.T_User
        ADD IsPlatformAdmin BIT NOT NULL CONSTRAINT DF_T_User_IsPlatformAdmin DEFAULT (0);
GO

UPDATE dbo.T_User
SET IsPlatformAdmin = 1
WHERE IdUser = 1;
GO

IF COL_LENGTH(N'dbo.T_Tenant', N'CorreoContacto') IS NULL
    ALTER TABLE dbo.T_Tenant ADD CorreoContacto NVARCHAR(100) NULL;
IF COL_LENGTH(N'dbo.T_Tenant', N'Telefono') IS NULL
    ALTER TABLE dbo.T_Tenant ADD Telefono NVARCHAR(20) NULL;
IF COL_LENGTH(N'dbo.T_Tenant', N'Plan') IS NULL
    ALTER TABLE dbo.T_Tenant ADD [Plan] NVARCHAR(50) NULL;
IF COL_LENGTH(N'dbo.T_Tenant', N'Notas') IS NULL
    ALTER TABLE dbo.T_Tenant ADD Notas NVARCHAR(500) NULL;
IF COL_LENGTH(N'dbo.T_Tenant', N'BloqueadoAt') IS NULL
    ALTER TABLE dbo.T_Tenant ADD BloqueadoAt DATETIME2 NULL;
IF COL_LENGTH(N'dbo.T_Tenant', N'BloqueadoPor') IS NULL
    ALTER TABLE dbo.T_Tenant ADD BloqueadoPor INT NULL;
IF COL_LENGTH(N'dbo.T_Tenant', N'UpdateDate') IS NULL
    ALTER TABLE dbo.T_Tenant ADD UpdateDate DATETIME2 NULL;
IF COL_LENGTH(N'dbo.T_Tenant', N'IdUserAction') IS NULL
    ALTER TABLE dbo.T_Tenant ADD IdUserAction INT NULL;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_Tenant_Activo'
      AND object_id = OBJECT_ID(N'dbo.T_Tenant')
)
    CREATE NONCLUSTERED INDEX IX_T_Tenant_Activo
        ON dbo.T_Tenant (Activo, Nombre);
GO
