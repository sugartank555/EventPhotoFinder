BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012071339_DuoiLinkChiaSeAlbum'
)
BEGIN
    ALTER TABLE [Album] ADD [DuoiLinkChiaSe] nvarchar(80) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012071339_DuoiLinkChiaSeAlbum'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_Album_DuoiLinkChiaSe] ON [Album] ([DuoiLinkChiaSe]) WHERE [DuoiLinkChiaSe] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261012071339_DuoiLinkChiaSeAlbum'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261012071339_DuoiLinkChiaSeAlbum', N'8.0.30');
END;
GO

COMMIT;
GO

