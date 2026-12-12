-- Optional manual seed for local/dev testing (not run by the application).
-- Replace mobile numbers before use.

IF NOT EXISTS (SELECT 1 FROM dbo.Subscriptions WHERE MobileNumber = N'+15550000001')
BEGIN
    INSERT INTO dbo.Subscriptions (Id, MobileNumber, Status, CreatedAtUtc, UpdatedAtUtc)
    VALUES (NEWID(), N'+15550000001', 1, SYSUTCDATETIME(), SYSUTCDATETIME());
END;
GO