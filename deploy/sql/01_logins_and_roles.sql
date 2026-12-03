/*
  APEC Shield — SQL Server logins, users and permissions (run BEFORE the first migration).

  Two principals, least privilege:
    apec_migrator  DDL; used only by CI/CD to apply EF Core migrations.
    apec_app       the running API: read/write data, NO DDL, NOT db_owner, so it can never disable
                   row-level security, alter the security policy or rewrite history tables.

  Passwords are passed as sqlcmd variables and never stored in this file:
    sqlcmd -S <server> -U <sysadmin> -i 01_logins_and_roles.sql ^
           -v DatabaseName="ApecShield" AppPassword="<strong-1>" MigratorPassword="<strong-2>"
  (A password must not contain a single quote.)

  The script is idempotent. Run 02_post_migration_permissions.sql after migrations.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

USE [master];

IF DB_ID(N'$(DatabaseName)') IS NULL
BEGIN
    DECLARE @create nvarchar(300) = N'CREATE DATABASE ' + QUOTENAME(N'$(DatabaseName)') + N';';
    EXEC (@create);
END;

IF SUSER_ID(N'apec_app') IS NULL
    CREATE LOGIN [apec_app] WITH PASSWORD = N'$(AppPassword)',
        CHECK_POLICY = ON, CHECK_EXPIRATION = OFF, DEFAULT_DATABASE = [$(DatabaseName)];

IF SUSER_ID(N'apec_migrator') IS NULL
    CREATE LOGIN [apec_migrator] WITH PASSWORD = N'$(MigratorPassword)',
        CHECK_POLICY = ON, CHECK_EXPIRATION = OFF, DEFAULT_DATABASE = [$(DatabaseName)];
GO

USE [$(DatabaseName)];

-- Schema for row-level security objects, owned by dbo so predicate functions and tables share an owner.
IF SCHEMA_ID(N'Security') IS NULL
    EXEC (N'CREATE SCHEMA [Security] AUTHORIZATION [dbo];');

-- ---------------------------------------------------------------------------------------------
-- Migrator: schema changes, including the row-level security policy.
-- ---------------------------------------------------------------------------------------------
IF DATABASE_PRINCIPAL_ID(N'apec_migrator') IS NULL
    CREATE USER [apec_migrator] FOR LOGIN [apec_migrator] WITH DEFAULT_SCHEMA = [dbo];

ALTER ROLE [db_ddladmin]   ADD MEMBER [apec_migrator];
ALTER ROLE [db_datareader] ADD MEMBER [apec_migrator];
ALTER ROLE [db_datawriter] ADD MEMBER [apec_migrator];
GRANT ALTER ANY SECURITY POLICY TO [apec_migrator];
GRANT REFERENCES ON SCHEMA::[dbo] TO [apec_migrator];   -- SCHEMABINDING predicate functions

-- ---------------------------------------------------------------------------------------------
-- Application: data only.
-- ---------------------------------------------------------------------------------------------
IF DATABASE_PRINCIPAL_ID(N'apec_app') IS NULL
    CREATE USER [apec_app] FOR LOGIN [apec_app] WITH DEFAULT_SCHEMA = [dbo];

ALTER ROLE [db_datareader] ADD MEMBER [apec_app];
ALTER ROLE [db_datawriter] ADD MEMBER [apec_app];

-- No DDL of any kind, and no way to touch the security policy or its predicate functions.
-- Predicate functions need no grant: they are evaluated by the security policy (ownership chaining).
DENY ALTER ANY SECURITY POLICY TO [apec_app];
DENY ALTER ANY SCHEMA TO [apec_app];
DENY CREATE TABLE, CREATE VIEW, CREATE FUNCTION, CREATE PROCEDURE TO [apec_app];
DENY VIEW DEFINITION TO [apec_app];

-- Sanity check: the application principal must never be a database owner.
IF IS_ROLEMEMBER(N'db_owner', N'apec_app') = 1
    THROW 50001, N'apec_app must not be a member of db_owner.', 1;

PRINT N'Logins and users are ready. Apply migrations as apec_migrator, then run 02_post_migration_permissions.sql.';
GO
