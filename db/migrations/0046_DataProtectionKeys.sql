SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO
SET XACT_ABORT ON;
GO

IF OBJECT_ID(N'dbo.T_DataProtectionKeys', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.T_DataProtectionKeys
    (
        Id UNIQUEIDENTIFIER NOT NULL
            CONSTRAINT PK_T_DataProtectionKeys PRIMARY KEY,
        FriendlyName NVARCHAR(255) NULL,
        Xml NVARCHAR(MAX) NOT NULL,
        CreationDate DATETIME2(7) NOT NULL
            CONSTRAINT DF_T_DataProtectionKeys_CreationDate
            DEFAULT SYSUTCDATETIME(),
        UpdateDate DATETIME2(7) NULL
    );
END;
GO
