IF NOT EXISTS (SELECT 1 FROM dbo.T_Menu WHERE MenuName = N'Configuracion')
BEGIN
    INSERT INTO dbo.T_Menu
        (MenuName, DescripcionMenu, IdMenuParent, OrderNumber, MenuURL, IdIcon, Active, IdUserAction)
    VALUES
        (N'Configuracion', N'Configuración del sistema', NULL, 26, N'configuracion', NULL, 1, 1);
END;
GO

INSERT INTO dbo.TR_User_Menu
    (IdMenu, IdUser, ToRead, ToCreate, ToUpdate, ToDelete, Active, CreationDate, IdUserAction, TenantId)
SELECT
    m.IdMenu,
    u.IdUser,
    1,
    1,
    1,
    1,
    1,
    SYSUTCDATETIME(),
    1,
    u.TenantId
FROM dbo.T_Menu m
CROSS JOIN dbo.T_User u
WHERE m.MenuName = N'Configuracion'
  AND u.Active = 1
  AND NOT EXISTS
  (
      SELECT 1
      FROM dbo.TR_User_Menu um
      WHERE um.IdMenu = m.IdMenu
        AND um.IdUser = u.IdUser
        AND um.TenantId = u.TenantId
  );
GO
