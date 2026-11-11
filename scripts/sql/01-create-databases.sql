-- SailNexus Production Database Initialization Script
-- Creates the required databases and configures basic settings

USE master;
GO

-- Create SailNexus main database
IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = 'SailNexus')
BEGIN
    CREATE DATABASE [SailNexus]
    ON (
        NAME = 'SailNexus_Data',
        FILENAME = '/var/opt/mssql/data/SailNexus.mdf',
        SIZE = 500MB,
        MAXSIZE = 10GB,
        FILEGROWTH = 50MB
    )
    LOG ON (
        NAME = 'SailNexus_Log',
        FILENAME = '/var/opt/mssql/log/SailNexus.ldf',
        SIZE = 100MB,
        MAXSIZE = 2GB,
        FILEGROWTH = 10MB
    );
    
    PRINT 'Created SailNexus database';
END
ELSE
BEGIN
    PRINT 'SailNexus database already exists';
END
GO

-- Create SailNexusIdentity database
IF NOT EXISTS (SELECT name FROM sys.databases WHERE name = 'SailNexusIdentity')
BEGIN
    CREATE DATABASE [SailNexusIdentity]
    ON (
        NAME = 'SailNexusIdentity_Data',
        FILENAME = '/var/opt/mssql/data/SailNexusIdentity.mdf',
        SIZE = 100MB,
        MAXSIZE = 2GB,
        FILEGROWTH = 25MB
    )
    LOG ON (
        NAME = 'SailNexusIdentity_Log',
        FILENAME = '/var/opt/mssql/log/SailNexusIdentity.ldf',
        SIZE = 50MB,
        MAXSIZE = 500MB,
        FILEGROWTH = 10MB
    );
    
    PRINT 'Created SailNexusIdentity database';
END
ELSE
BEGIN
    PRINT 'SailNexusIdentity database already exists';
END
GO

-- Configure database settings for performance and reliability
USE [SailNexus];
GO

-- Set database options for production
ALTER DATABASE [SailNexus] SET RECOVERY FULL;
ALTER DATABASE [SailNexus] SET AUTO_CLOSE OFF;
ALTER DATABASE [SailNexus] SET AUTO_SHRINK OFF;
ALTER DATABASE [SailNexus] SET AUTO_CREATE_STATISTICS ON;
ALTER DATABASE [SailNexus] SET AUTO_UPDATE_STATISTICS ON;
ALTER DATABASE [SailNexus] SET AUTO_UPDATE_STATISTICS_ASYNC ON;
ALTER DATABASE [SailNexus] SET PAGE_VERIFY CHECKSUM;
ALTER DATABASE [SailNexus] SET READ_COMMITTED_SNAPSHOT ON;

PRINT 'Configured SailNexus database settings';
GO

USE [SailNexusIdentity];
GO

-- Set database options for production
ALTER DATABASE [SailNexusIdentity] SET RECOVERY FULL;
ALTER DATABASE [SailNexusIdentity] SET AUTO_CLOSE OFF;
ALTER DATABASE [SailNexusIdentity] SET AUTO_SHRINK OFF;
ALTER DATABASE [SailNexusIdentity] SET AUTO_CREATE_STATISTICS ON;
ALTER DATABASE [SailNexusIdentity] SET AUTO_UPDATE_STATISTICS ON;
ALTER DATABASE [SailNexusIdentity] SET AUTO_UPDATE_STATISTICS_ASYNC ON;
ALTER DATABASE [SailNexusIdentity] SET PAGE_VERIFY CHECKSUM;
ALTER DATABASE [SailNexusIdentity] SET READ_COMMITTED_SNAPSHOT ON;

PRINT 'Configured SailNexusIdentity database settings';
GO

-- Create backup maintenance plan
USE master;
GO

-- Enable backup compression by default
EXEC sp_configure 'backup compression default', 1;
RECONFIGURE WITH OVERRIDE;

PRINT 'Database initialization completed successfully';
GO