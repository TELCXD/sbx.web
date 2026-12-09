SET ANSI_NULLS ON;
GO
SET QUOTED_IDENTIFIER ON;
GO

UPDATE dbo.T_User
SET IsPlatformAdmin = 1
WHERE IdUser = 1
   OR UserName = N'admin';
GO
