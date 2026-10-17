BEGIN TRANSACTION;
GO

SET XACT_ABORT ON;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017081141_TrangThaiDocThongBao'
)
BEGIN
    CREATE TABLE [TrangThaiDocChat] (
        [NguoiDungId] int NOT NULL,
        [ThoAnhId] int NOT NULL,
        [TinNhanCuoiDaDoc] bigint NOT NULL,
        CONSTRAINT [PK_TrangThaiDocChat] PRIMARY KEY ([NguoiDungId], [ThoAnhId]),
        CONSTRAINT [FK_TrangThaiDocChat_NguoiDung_NguoiDungId] FOREIGN KEY ([NguoiDungId]) REFERENCES [NguoiDung] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_TrangThaiDocChat_NguoiDung_ThoAnhId] FOREIGN KEY ([ThoAnhId]) REFERENCES [NguoiDung] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017081141_TrangThaiDocThongBao'
)
BEGIN
    CREATE TABLE [YeuCauGoiDaXem] (
        [NguoiDungId] int NOT NULL,
        [YeuCauDangKyGoiId] int NOT NULL,
        CONSTRAINT [PK_YeuCauGoiDaXem] PRIMARY KEY ([NguoiDungId], [YeuCauDangKyGoiId]),
        CONSTRAINT [FK_YeuCauGoiDaXem_NguoiDung_NguoiDungId] FOREIGN KEY ([NguoiDungId]) REFERENCES [NguoiDung] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_YeuCauGoiDaXem_YeuCauDangKyGoi_YeuCauDangKyGoiId] FOREIGN KEY ([YeuCauDangKyGoiId]) REFERENCES [YeuCauDangKyGoi] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017081141_TrangThaiDocThongBao'
)
BEGIN
    CREATE INDEX [IX_TrangThaiDocChat_ThoAnhId] ON [TrangThaiDocChat] ([ThoAnhId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017081141_TrangThaiDocThongBao'
)
BEGIN
    CREATE INDEX [IX_YeuCauGoiDaXem_YeuCauDangKyGoiId] ON [YeuCauGoiDaXem] ([YeuCauDangKyGoiId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017081141_TrangThaiDocThongBao'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261017081141_TrangThaiDocThongBao', N'8.0.30');
END;
GO

COMMIT;
GO

