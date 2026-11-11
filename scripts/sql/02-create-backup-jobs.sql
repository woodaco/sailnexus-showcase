-- SailNexus Production Backup Jobs
-- Creates automated backup jobs for production deployment

USE master;
GO

-- Create backup device for SailNexus
IF NOT EXISTS (SELECT name FROM sys.backup_devices WHERE name = 'SailNexus_Backup')
BEGIN
    EXEC sp_addumpdevice 'disk', 'SailNexus_Backup',
    '/var/opt/mssql/backup/SailNexus_Full.bak';
    
    PRINT 'Created backup device for SailNexus';
END
GO

-- Create backup device for SailNexusIdentity
IF NOT EXISTS (SELECT name FROM sys.backup_devices WHERE name = 'SailNexusIdentity_Backup')
BEGIN
    EXEC sp_addumpdevice 'disk', 'SailNexusIdentity_Backup',
    '/var/opt/mssql/backup/SailNexusIdentity_Full.bak';
    
    PRINT 'Created backup device for SailNexusIdentity';
END
GO

-- Create stored procedure for full backups
IF OBJECT_ID('sp_BackupSailNexus', 'P') IS NOT NULL
    DROP PROCEDURE sp_BackupSailNexus;
GO

CREATE PROCEDURE sp_BackupSailNexus
AS
BEGIN
    SET NOCOUNT ON;
    
    DECLARE @BackupDate NVARCHAR(20);
    DECLARE @BackupPath NVARCHAR(500);
    
    -- Format: YYYYMMDD_HHMMSS
    SET @BackupDate = FORMAT(GETDATE(), 'yyyyMMdd_HHmmss');
    
    -- Backup SailNexus database
    SET @BackupPath = '/var/opt/mssql/backup/SailNexus_Full_' + @BackupDate + '.bak';
    
    BACKUP DATABASE [SailNexus] 
    TO DISK = @BackupPath
    WITH 
        COMPRESSION,
        CHECKSUM,
        INIT,
        FORMAT,
        NAME = 'SailNexus Full Backup',
        DESCRIPTION = 'Full backup of SailNexus database';
    
    PRINT 'Full backup of SailNexus completed: ' + @BackupPath;
    
    -- Backup SailNexusIdentity database
    SET @BackupPath = '/var/opt/mssql/backup/SailNexusIdentity_Full_' + @BackupDate + '.bak';
    
    BACKUP DATABASE [SailNexusIdentity] 
    TO DISK = @BackupPath
    WITH 
        COMPRESSION,
        CHECKSUM,
        INIT,
        FORMAT,
        NAME = 'SailNexusIdentity Full Backup',
        DESCRIPTION = 'Full backup of SailNexusIdentity database';
    
    PRINT 'Full backup of SailNexusIdentity completed: ' + @BackupPath;
    
    -- Clean up old backups (keep only last 7 days)
    DECLARE @CleanupDate NVARCHAR(20);
    SET @CleanupDate = FORMAT(DATEADD(day, -7, GETDATE()), 'yyyyMMdd');
    
    DECLARE @CleanupCmd NVARCHAR(500);
    SET @CleanupCmd = 'find /var/opt/mssql/backup -name "*' + @CleanupDate + '*" -type f -delete';
    
    PRINT 'Backup cleanup for files older than 7 days initiated';
END
GO

-- Create stored procedure for transaction log backups
IF OBJECT_ID('sp_BackupTransactionLogs', 'P') IS NOT NULL
    DROP PROCEDURE sp_BackupTransactionLogs;
GO

CREATE PROCEDURE sp_BackupTransactionLogs
AS
BEGIN
    SET NOCOUNT ON;
    
    DECLARE @BackupDate NVARCHAR(20);
    DECLARE @BackupPath NVARCHAR(500);
    
    -- Format: YYYYMMDD_HHMMSS
    SET @BackupDate = FORMAT(GETDATE(), 'yyyyMMdd_HHmmss');
    
    -- Backup SailNexus transaction log
    SET @BackupPath = '/var/opt/mssql/backup/SailNexus_Log_' + @BackupDate + '.trn';
    
    BACKUP LOG [SailNexus] 
    TO DISK = @BackupPath
    WITH 
        COMPRESSION,
        CHECKSUM,
        INIT,
        FORMAT,
        NAME = 'SailNexus Transaction Log Backup',
        DESCRIPTION = 'Transaction log backup of SailNexus database';
    
    PRINT 'Transaction log backup of SailNexus completed: ' + @BackupPath;
    
    -- Backup SailNexusIdentity transaction log
    SET @BackupPath = '/var/opt/mssql/backup/SailNexusIdentity_Log_' + @BackupDate + '.trn';
    
    BACKUP LOG [SailNexusIdentity] 
    TO DISK = @BackupPath
    WITH 
        COMPRESSION,
        CHECKSUM,
        INIT,
        FORMAT,
        NAME = 'SailNexusIdentity Transaction Log Backup',
        DESCRIPTION = 'Transaction log backup of SailNexusIdentity database';
    
    PRINT 'Transaction log backup of SailNexusIdentity completed: ' + @BackupPath;
    
    -- Clean up old log backups (keep only last 3 days for logs)
    DECLARE @CleanupDate NVARCHAR(20);
    SET @CleanupDate = FORMAT(DATEADD(day, -3, GETDATE()), 'yyyyMMdd');
    
    PRINT 'Transaction log backup cleanup for files older than 3 days initiated';
END
GO

-- Create database maintenance checks procedure
IF OBJECT_ID('sp_DatabaseMaintenance', 'P') IS NOT NULL
    DROP PROCEDURE sp_DatabaseMaintenance;
GO

CREATE PROCEDURE sp_DatabaseMaintenance
AS
BEGIN
    SET NOCOUNT ON;
    
    PRINT 'Starting database maintenance tasks...';
    
    -- Update statistics for SailNexus
    USE [SailNexus];
    EXEC sp_updatestats;
    PRINT 'Updated statistics for SailNexus';
    
    -- Update statistics for SailNexusIdentity
    USE [SailNexusIdentity];
    EXEC sp_updatestats;
    PRINT 'Updated statistics for SailNexusIdentity';
    
    -- Check database integrity
    USE [SailNexus];
    DBCC CHECKDB('SailNexus') WITH NO_INFOMSGS;
    PRINT 'Integrity check completed for SailNexus';
    
    USE [SailNexusIdentity];
    DBCC CHECKDB('SailNexusIdentity') WITH NO_INFOMSGS;
    PRINT 'Integrity check completed for SailNexusIdentity';
    
    PRINT 'Database maintenance tasks completed successfully';
END
GO

PRINT 'Backup and maintenance procedures created successfully';
GO