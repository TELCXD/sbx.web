IF NOT EXISTS (SELECT 1 FROM dbo.T_Menu WHERE MenuName = N'VentasRegistradas')
BEGIN
    INSERT INTO dbo.T_Menu
        (MenuName, DescripcionMenu, IdMenuParent, OrderNumber, MenuURL, IdIcon, Active, IdUserAction)
    VALUES
        (N'VentasRegistradas', N'Ventas registradas', NULL, 28, N'ventas-registradas', NULL, 1, 1);
END;
GO

DECLARE @VentasId INT = (
    SELECT TOP (1) IdMenu
    FROM dbo.T_Menu
    WHERE MenuURL = N'ventas'
    ORDER BY IdMenu
);
DECLARE @VentasRegistradasId INT = (
    SELECT TOP (1) IdMenu
    FROM dbo.T_Menu
    WHERE MenuURL = N'ventas-registradas'
    ORDER BY IdMenu
);

IF @VentasId IS NOT NULL AND @VentasRegistradasId IS NOT NULL
BEGIN
    INSERT INTO dbo.TR_User_Menu
        (IdMenu, IdUser, ToRead, ToCreate, ToUpdate, ToDelete, Active, CreationDate, IdUserAction, TenantId)
    SELECT
        @VentasRegistradasId,
        um.IdUser,
        1,
        0,
        0,
        0,
        1,
        SYSUTCDATETIME(),
        um.IdUserAction,
        um.TenantId
    FROM dbo.TR_User_Menu um
    WHERE um.IdMenu = @VentasId
      AND um.Active = 1
      AND um.ToRead = 1
      AND NOT EXISTS
      (
          SELECT 1
          FROM dbo.TR_User_Menu existing
          WHERE existing.TenantId = um.TenantId
            AND existing.IdUser = um.IdUser
            AND existing.IdMenu = @VentasRegistradasId
      );

    INSERT INTO dbo.TR_Role_Menu
        (TenantId, IdRole, IdMenu, ToRead, ToCreate, ToUpdate, ToDelete, Active, CreationDate, IdUserAction)
    SELECT
        rm.TenantId,
        rm.IdRole,
        @VentasRegistradasId,
        1,
        0,
        0,
        0,
        1,
        SYSUTCDATETIME(),
        rm.IdUserAction
    FROM dbo.TR_Role_Menu rm
    WHERE rm.IdMenu = @VentasId
      AND rm.Active = 1
      AND rm.ToRead = 1
      AND NOT EXISTS
      (
          SELECT 1
          FROM dbo.TR_Role_Menu existing
          WHERE existing.TenantId = rm.TenantId
            AND existing.IdRole = rm.IdRole
            AND existing.IdMenu = @VentasRegistradasId
      );
END;
GO
