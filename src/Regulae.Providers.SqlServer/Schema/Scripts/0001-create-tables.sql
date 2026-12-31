-- Creates the tables of the Regulae SQL Server provider (schema version 1).
--
-- The provider runs this script by itself, unless SchemaManagement is set to ValidateOnly. To run
-- it by hand, replace $(SchemaName) with the name of the schema, or use sqlcmd:
--
--     sqlcmd -S <server> -d <database> -v SchemaName=regulae -i 0001-create-tables.sql
--
-- The sizes of the Name columns can be changed to your needs. The provider reads them from the
-- database. An index key fits 850 characters, or 848 for the names of rules. Keep the names of
-- tables, columns and constraints, the collation of names and the unique constraints.
--
-- The provider fills Created and Updated, in UTC. They are the same until the row is changed.

SET XACT_ABORT ON;
BEGIN TRANSACTION;

IF SCHEMA_ID(N'$(SchemaName)') IS NULL
    EXEC (N'CREATE SCHEMA [$(SchemaName)]');

CREATE TABLE [$(SchemaName)].[SchemaVersions] (
    [Version]   int          NOT NULL CONSTRAINT [PK_SchemaVersions] PRIMARY KEY,
    [AppliedOn] datetime2(7) NOT NULL CONSTRAINT [DF_SchemaVersions_AppliedOn] DEFAULT SYSUTCDATETIME()
);

CREATE TABLE [$(SchemaName)].[Rulesets] (
    [Id]       int IDENTITY  NOT NULL CONSTRAINT [PK_Rulesets] PRIMARY KEY,
    [Name]     nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [Created]  datetime2(7)  NOT NULL,
    [Updated]  datetime2(7)  NOT NULL,
    CONSTRAINT [UQ_Rulesets_Name] UNIQUE ([Name])
);

CREATE TABLE [$(SchemaName)].[Conditions] (
    [Id]       int IDENTITY  NOT NULL CONSTRAINT [PK_Conditions] PRIMARY KEY,
    [Name]     nvarchar(200) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [DataType] varchar(20)   NOT NULL,
    [Created]  datetime2(7)  NOT NULL,
    [Updated]  datetime2(7)  NOT NULL,
    CONSTRAINT [UQ_Conditions_Name] UNIQUE ([Name])
);

CREATE TABLE [$(SchemaName)].[Rules] (
    [Id]            int IDENTITY  NOT NULL,
    [RulesetId]     int           NOT NULL,
    [Name]          nvarchar(500) COLLATE Latin1_General_100_BIN2 NOT NULL,
    [DateBegin]     datetime2(7)  NOT NULL,
    [DateEnd]       datetime2(7)  NULL,
    [Priority]      int           NOT NULL,
    [Active]        bit           NOT NULL,
    [Content]       nvarchar(max) NOT NULL,
    [RootCondition] nvarchar(max) NULL,
    [Created]       datetime2(7)  NOT NULL,
    [Updated]       datetime2(7)  NOT NULL,
    CONSTRAINT [PK_Rules] PRIMARY KEY CLUSTERED ([RulesetId], [Id]),
    CONSTRAINT [FK_Rules_Rulesets] FOREIGN KEY ([RulesetId]) REFERENCES [$(SchemaName)].[Rulesets] ([Id]),
    CONSTRAINT [UQ_Rules_Name] UNIQUE NONCLUSTERED ([Name], [RulesetId]),
    CONSTRAINT [UQ_Rules_Priority] UNIQUE NONCLUSTERED ([RulesetId], [Priority]),
    CONSTRAINT [CK_Rules_Priority] CHECK ([Priority] > 0),
    CONSTRAINT [CK_Rules_RootCondition] CHECK ([RootCondition] IS NULL OR ISJSON([RootCondition]) = 1)
);

INSERT INTO [$(SchemaName)].[SchemaVersions] ([Version]) VALUES (1);

COMMIT TRANSACTION;
