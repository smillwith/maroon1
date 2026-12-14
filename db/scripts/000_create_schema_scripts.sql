-- Journal of applied schema scripts (Functions startup migrator).
-- Apply once per database; subsequent runs skip scripts already listed here.

IF OBJECT_ID(N'dbo.SchemaScripts', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SchemaScripts
    (
        Name            nvarchar(260)    NOT NULL
            CONSTRAINT PK_SchemaScripts PRIMARY KEY,
        AppliedAtUtc    datetime2(7)     NOT NULL
            CONSTRAINT DF_SchemaScripts_AppliedAtUtc DEFAULT (SYSUTCDATETIME())
    );
END
GO
