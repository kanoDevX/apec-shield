/*
  APEC Shield — object-level permissions that need the tables to exist (run AFTER migrations).

    sqlcmd -S <server> -U <sysadmin> -i 02_post_migration_permissions.sql -v DatabaseName="ApecShield"

  Idempotent: safe to run after every deployment.
*/
SET NOCOUNT ON;
SET XACT_ABORT ON;

USE [$(DatabaseName)];

IF DATABASE_PRINCIPAL_ID(N'apec_app') IS NULL
    THROW 50002, N'Run 01_logins_and_roles.sql first.', 1;

-- Audit log is append-only for the application (security control #15).
IF OBJECT_ID(N'dbo.AuditLogs', N'U') IS NOT NULL
    DENY UPDATE, DELETE ON OBJECT::[dbo].[AuditLogs] TO [apec_app];

-- Violation events: updates/deletes are already limited to role System by row-level security
-- (needed for lawful data erasure), so no object-level DENY here.

-- Migration history belongs to the migrator.
IF OBJECT_ID(N'dbo.__EFMigrationsHistory', N'U') IS NOT NULL
    DENY INSERT, UPDATE, DELETE ON OBJECT::[dbo].[__EFMigrationsHistory] TO [apec_app];

-- Verify that row-level security is on.
IF NOT EXISTS (SELECT 1 FROM sys.security_policies WHERE name = N'ApecShieldAccessPolicy' AND is_enabled = 1)
    THROW 50003, N'Row-level security policy ApecShieldAccessPolicy is missing or disabled.', 1;

PRINT N'Post-migration permissions applied; row-level security is enabled.';
GO
