-- Per-Subscriber symmetric key for at-rest message obfuscation (first pass; reversible in DB).

IF OBJECT_ID(N'dbo.Subscribers', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Subscribers', N'MessageProtectionKey') IS NULL
BEGIN
    ALTER TABLE dbo.Subscribers
        ADD MessageProtectionKey nvarchar(64) NULL;
END
GO