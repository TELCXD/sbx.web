UPDATE dbo.TR_User_Menu
SET ToRead = 1,
    ToCreate = 0,
    ToUpdate = 1,
    ToDelete = 0,
    UpdateDate = SYSUTCDATETIME(),
    IdUserAction = 1
WHERE IdMenu = 12;
GO
