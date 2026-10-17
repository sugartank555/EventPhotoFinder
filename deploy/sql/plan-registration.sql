BEGIN TRANSACTION;
GO

SET XACT_ABORT ON;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017071913_ThemYeuCauDangKyGoi'
)
BEGIN
    CREATE TABLE [YeuCauDangKyGoi] (
        [Id] int NOT NULL IDENTITY,
        [StudioId] int NOT NULL,
        [GoiDichVuId] int NOT NULL,
        [CauHinhGoi] nvarchar(max) NOT NULL,
        [GiaDeXuat] decimal(18,0) NULL,
        [GiaChot] decimal(18,0) NULL,
        [CachApDung] int NOT NULL,
        [TrangThai] int NOT NULL,
        [NgayTao] datetime2 NOT NULL,
        [HanThanhToan] datetime2 NULL,
        [NgayThanhToan] datetime2 NULL,
        [MaGiaoDich] nvarchar(200) NULL,
        [DangKyGoiId] int NULL,
        [PhienBan] int NOT NULL,
        CONSTRAINT [PK_YeuCauDangKyGoi] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_YeuCauDangKyGoi_DangKyGoi_DangKyGoiId] FOREIGN KEY ([DangKyGoiId]) REFERENCES [DangKyGoi] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_YeuCauDangKyGoi_GoiDichVu_GoiDichVuId] FOREIGN KEY ([GoiDichVuId]) REFERENCES [GoiDichVu] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_YeuCauDangKyGoi_Studio_StudioId] FOREIGN KEY ([StudioId]) REFERENCES [Studio] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017071913_ThemYeuCauDangKyGoi'
)
BEGIN
    CREATE TABLE [LichSuYeuCauGoi] (
        [Id] bigint NOT NULL IDENTITY,
        [YeuCauDangKyGoiId] int NOT NULL,
        [NguoiDungId] int NOT NULL,
        [NgayTao] datetime2 NOT NULL,
        [NoiDung] nvarchar(2000) NOT NULL,
        CONSTRAINT [PK_LichSuYeuCauGoi] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_LichSuYeuCauGoi_NguoiDung_NguoiDungId] FOREIGN KEY ([NguoiDungId]) REFERENCES [NguoiDung] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_LichSuYeuCauGoi_YeuCauDangKyGoi_YeuCauDangKyGoiId] FOREIGN KEY ([YeuCauDangKyGoiId]) REFERENCES [YeuCauDangKyGoi] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017071913_ThemYeuCauDangKyGoi'
)
BEGIN
    CREATE INDEX [IX_LichSuYeuCauGoi_NguoiDungId] ON [LichSuYeuCauGoi] ([NguoiDungId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017071913_ThemYeuCauDangKyGoi'
)
BEGIN
    CREATE INDEX [IX_LichSuYeuCauGoi_YeuCauDangKyGoiId] ON [LichSuYeuCauGoi] ([YeuCauDangKyGoiId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017071913_ThemYeuCauDangKyGoi'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_YeuCauDangKyGoi_DangKyGoiId] ON [YeuCauDangKyGoi] ([DangKyGoiId]) WHERE [DangKyGoiId] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017071913_ThemYeuCauDangKyGoi'
)
BEGIN
    CREATE INDEX [IX_YeuCauDangKyGoi_GoiDichVuId] ON [YeuCauDangKyGoi] ([GoiDichVuId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017071913_ThemYeuCauDangKyGoi'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_YeuCauDangKyGoi_MaGiaoDich] ON [YeuCauDangKyGoi] ([MaGiaoDich]) WHERE [MaGiaoDich] IS NOT NULL');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017071913_ThemYeuCauDangKyGoi'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [IX_YeuCauDangKyGoi_StudioId_GoiDichVuId] ON [YeuCauDangKyGoi] ([StudioId], [GoiDichVuId]) WHERE [TrangThai] IN (0, 1)');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017071913_ThemYeuCauDangKyGoi'
)
BEGIN
    CREATE INDEX [IX_YeuCauDangKyGoi_TrangThai_NgayTao] ON [YeuCauDangKyGoi] ([TrangThai], [NgayTao]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261017071913_ThemYeuCauDangKyGoi'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261017071913_ThemYeuCauDangKyGoi', N'8.0.30');
END;
GO

COMMIT;
GO

