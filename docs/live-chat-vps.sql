BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261014041857_ThemLiveChat'
)
BEGIN
    CREATE TABLE [TinNhanChat] (
        [Id] bigint NOT NULL IDENTITY,
        [ThoAnhId] int NOT NULL,
        [NguoiGuiId] int NOT NULL,
        [TuQuanTriVien] bit NOT NULL,
        [NoiDung] nvarchar(2000) NOT NULL,
        [NgayGui] datetime2 NOT NULL,
        [MaYeuCau] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_TinNhanChat] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_TinNhanChat_NguoiDung_NguoiGuiId] FOREIGN KEY ([NguoiGuiId]) REFERENCES [NguoiDung] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TinNhanChat_NguoiDung_ThoAnhId] FOREIGN KEY ([ThoAnhId]) REFERENCES [NguoiDung] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261014041857_ThemLiveChat'
)
BEGIN
    CREATE UNIQUE INDEX [IX_TinNhanChat_NguoiGuiId_MaYeuCau] ON [TinNhanChat] ([NguoiGuiId], [MaYeuCau]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261014041857_ThemLiveChat'
)
BEGIN
    CREATE INDEX [IX_TinNhanChat_ThoAnhId_Id] ON [TinNhanChat] ([ThoAnhId], [Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261014041857_ThemLiveChat'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261014041857_ThemLiveChat', N'8.0.30');
END;
GO

COMMIT;
GO

