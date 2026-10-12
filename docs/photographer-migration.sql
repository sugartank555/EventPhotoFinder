BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009103000_BaoVeMaChiaSeAlbum'
)
BEGIN
    ALTER TABLE [Album] ADD [MaChiaSeBaoVe] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009103000_BaoVeMaChiaSeAlbum'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261009103000_BaoVeMaChiaSeAlbum', N'8.0.30');
END;
GO

COMMIT;
GO

