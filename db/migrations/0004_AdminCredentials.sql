UPDATE dbo.T_User
SET Password = N'$argon2id$v=19$m=65536,t=3,p=1$Ff8fM5nSbYHT30SDPPWD0g$XFdRzmX34ecncQd+PUnX2yHQKWlCkGrF0sk3aYvNoKk',
    UpdateDate = SYSUTCDATETIME(),
    Active = 1
WHERE UserName = N'admin';
GO
