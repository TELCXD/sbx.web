SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UIX_Tenant_T_Role'
      AND object_id = OBJECT_ID(N'dbo.T_Role')
)
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_T_Role
        ON dbo.T_Role(TenantId, IdRole);
GO

IF OBJECT_ID(N'dbo.TR_Role_Menu', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.TR_Role_Menu
    (
        IdRoleMenu INT IDENTITY(1,1) NOT NULL,
        TenantId INT NOT NULL,
        IdRole INT NOT NULL,
        IdMenu INT NOT NULL,
        ToRead BIT NOT NULL CONSTRAINT DF_TR_Role_Menu_ToRead DEFAULT(0),
        ToCreate BIT NOT NULL CONSTRAINT DF_TR_Role_Menu_ToCreate DEFAULT(0),
        ToUpdate BIT NOT NULL CONSTRAINT DF_TR_Role_Menu_ToUpdate DEFAULT(0),
        ToDelete BIT NOT NULL CONSTRAINT DF_TR_Role_Menu_ToDelete DEFAULT(0),
        Active BIT NOT NULL CONSTRAINT DF_TR_Role_Menu_Active DEFAULT(1),
        CreationDate DATETIME2(7) NULL,
        UpdateDate DATETIME2(7) NULL,
        IdUserAction INT NULL,
        CONSTRAINT PK_TR_Role_Menu PRIMARY KEY CLUSTERED (IdRoleMenu),
        CONSTRAINT FK_TR_Role_Menu_T_Tenant
            FOREIGN KEY (TenantId) REFERENCES dbo.T_Tenant(TenantId),
        CONSTRAINT FK_TR_Role_Menu_T_Menu
            FOREIGN KEY (IdMenu) REFERENCES dbo.T_Menu(IdMenu),
        CONSTRAINT FK_TR_Role_Menu_T_Role
            FOREIGN KEY (TenantId, IdRole) REFERENCES dbo.T_Role(TenantId, IdRole),
        CONSTRAINT FK_Tenant_TR_Role_Menu_T_User_IdUserAction
            FOREIGN KEY (TenantId, IdUserAction) REFERENCES dbo.T_User(TenantId, IdUser),
        CONSTRAINT UQ_TR_Role_Menu UNIQUE (TenantId, IdRole, IdMenu)
    );
END
GO

IF OBJECT_ID(N'dbo.TRG_Tenant_TR_Role_Menu', N'TR') IS NOT NULL
    DROP TRIGGER dbo.TRG_Tenant_TR_Role_Menu;
GO
CREATE TRIGGER dbo.TRG_Tenant_TR_Role_Menu
ON dbo.TR_Role_Menu
AFTER INSERT, UPDATE
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @Ctx INT = dbo.fn_SbxCurrentTenantId();
    IF @Ctx IS NULL RETURN;

    IF EXISTS (SELECT 1 FROM inserted WHERE TenantId IS NULL OR TenantId <> @Ctx)
    BEGIN
        RAISERROR(N'Tenant inválido para TR_Role_Menu.', 16, 1);
        ROLLBACK TRANSACTION;
        RETURN;
    END
END
GO

;WITH Duplicates AS
(
    SELECT
        IdUserMenu,
        ROW_NUMBER() OVER (
            PARTITION BY TenantId, IdUser, IdMenu
            ORDER BY IdUserMenu
        ) AS RowNumber
    FROM dbo.TR_User_Menu
)
DELETE FROM Duplicates WHERE RowNumber > 1;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UIX_Tenant_TR_User_Menu'
      AND object_id = OBJECT_ID(N'dbo.TR_User_Menu')
)
    CREATE UNIQUE NONCLUSTERED INDEX UIX_Tenant_TR_User_Menu
        ON dbo.TR_User_Menu(TenantId, IdUser, IdMenu);
GO
