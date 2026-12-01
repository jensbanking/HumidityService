-- Creates the contained database user for the Function App's managed identity and grants it read/write
-- access to the data. Run by the deploy pipeline after the migrations; safe to run again.
--
-- sqlcmd variables:
--   FunctionAppName      the Function App's name, used as the user name
--   FunctionAppClientId  the client (application) id of its system-assigned managed identity
--
-- The user is created from the client id (WITH SID ..., TYPE = E) rather than FROM EXTERNAL PROVIDER:
-- the latter makes Azure SQL look the identity up in Microsoft Entra ID, which needs the SQL server's own
-- identity to hold the Directory Readers role when a service principal (the pipeline) runs it.
SET NOCOUNT ON;

DECLARE @name sysname = N'$(FunctionAppName)';
DECLARE @sid varbinary(16) = CAST(CAST(N'$(FunctionAppClientId)' AS uniqueidentifier) AS varbinary(16));
DECLARE @existingSid varbinary(85) = (SELECT sid FROM sys.database_principals WHERE name = @name);
DECLARE @user nvarchar(258) = QUOTENAME(@name);
DECLARE @sql nvarchar(max);

IF @existingSid IS NOT NULL AND @existingSid <> @sid
BEGIN
    -- The Function App was recreated and has a new identity: replace the stale user.
    PRINT N'Replacing database user ' + @name + N' (its managed identity changed).';
    SET @sql = N'DROP USER ' + @user + N';';
    EXEC sys.sp_executesql @sql;
    SET @existingSid = NULL;
END

IF @existingSid IS NULL
BEGIN
    PRINT N'Creating database user ' + @name + N'.';
    SET @sql = N'CREATE USER ' + @user + N' WITH SID = ' + CONVERT(nvarchar(68), @sid, 1) + N', TYPE = E;';
    EXEC sys.sp_executesql @sql;
END

-- Adding an existing member is a no-op.
SET @sql = N'ALTER ROLE db_datareader ADD MEMBER ' + @user + N'; ALTER ROLE db_datawriter ADD MEMBER ' + @user + N';';
EXEC sys.sp_executesql @sql;
