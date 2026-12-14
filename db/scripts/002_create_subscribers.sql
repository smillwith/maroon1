-- Subscriber identity for SMS and web login (phone + password hash).
-- Apply against the Maroon1 database before enabling register/login.

IF OBJECT_ID(N'dbo.Subscribers', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Subscribers
    (
        Id              uniqueidentifier NOT NULL
            CONSTRAINT PK_Subscribers PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        PhoneNumber     nvarchar(20)     NOT NULL,
        PasswordHash    nvarchar(500)    NOT NULL,
        DisplayName     nvarchar(200)    NULL,
        IsActive        bit              NOT NULL
            CONSTRAINT DF_Subscribers_IsActive DEFAULT (1),
        CreatedAt       datetime2(7)     NOT NULL
            CONSTRAINT DF_Subscribers_CreatedAt DEFAULT (SYSUTCDATETIME())
    );

    CREATE UNIQUE INDEX UX_Subscribers_PhoneNumber
        ON dbo.Subscribers (PhoneNumber);
END
GO
