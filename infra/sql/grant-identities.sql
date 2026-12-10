-- Grants the deployed identities least-privilege access to the existing IRMA database.
-- Run once per environment, connected to the IRMA database as a Microsoft Entra admin of the SQL server
-- (sqlcmd -G -S <server> -d <database> -i grant-identities.sql
--          -v ApiIdentity="id-<env>-api" MigrationIdentity="id-<env>-migrate").
-- Identity names are the API_IDENTITY_NAME and MIGRATION_IDENTITY_NAME outputs of the Bicep deployment.

DECLARE @api sysname = N'$(ApiIdentity)';
DECLARE @migration sysname = N'$(MigrationIdentity)';
DECLARE @sql nvarchar(max);

-- API identity: read and write data only. No schema changes.
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = @api)
BEGIN
    SET @sql = N'CREATE USER ' + QUOTENAME(@api) + N' FROM EXTERNAL PROVIDER;';
    EXEC (@sql);
END;
SET @sql = N'ALTER ROLE db_datareader ADD MEMBER ' + QUOTENAME(@api) + N';'
         + N'ALTER ROLE db_datawriter ADD MEMBER ' + QUOTENAME(@api) + N';';
EXEC (@sql);

-- Migration identity: applies EF Core migrations in the pipeline (tables, indexes), never used by the app.
IF NOT EXISTS (SELECT 1 FROM sys.database_principals WHERE name = @migration)
BEGIN
    SET @sql = N'CREATE USER ' + QUOTENAME(@migration) + N' FROM EXTERNAL PROVIDER;';
    EXEC (@sql);
END;
SET @sql = N'ALTER ROLE db_ddladmin ADD MEMBER ' + QUOTENAME(@migration) + N';'
         + N'ALTER ROLE db_datareader ADD MEMBER ' + QUOTENAME(@migration) + N';'
         + N'ALTER ROLE db_datawriter ADD MEMBER ' + QUOTENAME(@migration) + N';';
EXEC (@sql);
