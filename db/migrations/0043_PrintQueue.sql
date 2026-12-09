SET ANSI_NULLS ON;
SET QUOTED_IDENTIFIER ON;
GO

IF OBJECT_ID(N'dbo.T_PrintTerminal', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_PrintTerminal
    (
        IdTerminal INT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_T_PrintTerminal PRIMARY KEY,
        TenantId INT NOT NULL,
        IdTienda INT NULL,
        Codigo NVARCHAR(50) NOT NULL,
        Nombre NVARCHAR(100) NOT NULL,
        ApiKeyHash CHAR(64) NOT NULL,
        Activo BIT NOT NULL CONSTRAINT DF_T_PrintTerminal_Activo DEFAULT (1),
        LastSeenAt DATETIME2 NULL,
        CreationDate DATETIME2 NOT NULL
            CONSTRAINT DF_T_PrintTerminal_CreationDate DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT UQ_T_PrintTerminal_Codigo UNIQUE (TenantId, Codigo),
        CONSTRAINT UQ_T_PrintTerminal_ApiKeyHash UNIQUE (ApiKeyHash)
    );
END;
GO

IF OBJECT_ID(N'dbo.T_PrintJob', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_PrintJob
    (
        Id BIGINT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_T_PrintJob PRIMARY KEY,
        TenantId INT NOT NULL,
        IdTienda INT NULL,
        IdTerminal INT NULL,
        Tipo NVARCHAR(30) NOT NULL,
        RefId INT NULL,
        Titulo NVARCHAR(200) NULL,
        Payload NVARCHAR(MAX) NOT NULL,
        Estado NVARCHAR(20) NOT NULL,
        Intentos INT NOT NULL CONSTRAINT DF_T_PrintJob_Intentos DEFAULT (0),
        NextAttemptAt DATETIME2 NULL,
        CreadoEn DATETIME2 NOT NULL
            CONSTRAINT DF_T_PrintJob_CreadoEn DEFAULT (SYSUTCDATETIME()),
        TomadoEn DATETIME2 NULL,
        CompletadoEn DATETIME2 NULL,
        Error NVARCHAR(500) NULL,
        CONSTRAINT CK_T_PrintJob_Estado
            CHECK (Estado IN (N'Pending', N'Taken', N'Done', N'Failed', N'Expired'))
    );
END;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_PrintTerminal_Tenant'
      AND object_id = OBJECT_ID(N'dbo.T_PrintTerminal')
)
    CREATE INDEX IX_T_PrintTerminal_Tenant
        ON dbo.T_PrintTerminal(TenantId, Activo);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_PrintJob_Claim'
      AND object_id = OBJECT_ID(N'dbo.T_PrintJob')
)
    CREATE INDEX IX_T_PrintJob_Claim
        ON dbo.T_PrintJob(TenantId, Estado, NextAttemptAt)
        INCLUDE (IdTienda, IdTerminal, Intentos, CreadoEn);
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'IX_T_PrintJob_Terminal'
      AND object_id = OBJECT_ID(N'dbo.T_PrintJob')
)
    CREATE INDEX IX_T_PrintJob_Terminal
        ON dbo.T_PrintJob(TenantId, IdTerminal, Estado);
GO
