-- AutoCar: add order document deadlines after the initial schema is installed.
-- Run in a new SSMS query; stop API writes while upgrading. Existing order data is preserved.
USE [AutoCarDB];
GO
SET XACT_ABORT ON;
IF @@TRANCOUNT <> 0 THROW 51000, N'Use a new query without an open transaction.', 1;
BEGIN TRY
    BEGIN TRANSACTION;
    IF NOT EXISTS (SELECT 1 FROM [dbo].[__EFMigrationsHistory] WHERE [MigrationId]=N'20261030041022_InitialCreate')
        THROW 51000, N'Install the initial AutoCar schema before this upgrade.', 1;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219172208_OrderDocumentTerms'
)
BEGIN
    ALTER TABLE [Orders] ADD [DeliveryDueAt] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219172208_OrderDocumentTerms'
)
BEGIN
    ALTER TABLE [Orders] ADD [PaymentDueAt] datetimeoffset NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219172208_OrderDocumentTerms'
)
BEGIN
    ALTER TABLE [Orders] ADD [WarrantyMonths] int NULL;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261219172208_OrderDocumentTerms'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261219172208_OrderDocumentTerms', N'8.0.31');
END;


    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF XACT_STATE() <> 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO
