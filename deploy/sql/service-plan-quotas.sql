BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    ALTER TABLE [Studio] ADD [DaDoiSoatDungLuong] bit NOT NULL DEFAULT CAST(0 AS bit);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    ALTER TABLE [GoiDichVu] ADD [DungLuongToiDaBytes] bigint NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    ALTER TABLE [GoiDichVu] ADD [GiaDichVu] decimal(18,0) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    ALTER TABLE [GoiDichVu] ADD [SoAlbumHoatDongToiDa] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    ALTER TABLE [GoiDichVu] ADD [SoAnhQuetKhuonMatMoiThang] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    ALTER TABLE [GoiDichVu] ADD [SoLuotTimKhuonMatMoiThang] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    ALTER TABLE [GoiDichVu] ADD [SoNgayHieuLuc] int NOT NULL DEFAULT 30;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    ALTER TABLE [DangKyGoi] ADD [CauHinhGoi] nvarchar(max) NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    CREATE TABLE [SuDungGoiThang] (
        [StudioId] int NOT NULL,
        [Thang] datetime2 NOT NULL,
        [SoAnhQuet] int NOT NULL,
        [SoLuotTim] int NOT NULL,
        CONSTRAINT [PK_SuDungGoiThang] PRIMARY KEY ([StudioId], [Thang]),
        CONSTRAINT [FK_SuDungGoiThang_Studio_StudioId] FOREIGN KEY ([StudioId]) REFERENCES [Studio] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    CREATE TABLE [TepLuuTru] (
        [DuongDan] nvarchar(450) NOT NULL,
        [StudioId] int NOT NULL,
        [AlbumId] int NULL,
        [SoBytes] bigint NOT NULL,
        [MaGiuCho] nvarchar(32) NULL,
        [GiuChoDen] datetime2 NULL,
        CONSTRAINT [PK_TepLuuTru] PRIMARY KEY ([DuongDan]),
        CONSTRAINT [FK_TepLuuTru_Studio_StudioId] FOREIGN KEY ([StudioId]) REFERENCES [Studio] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    CREATE INDEX [IX_TepLuuTru_AlbumId] ON [TepLuuTru] ([AlbumId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    CREATE INDEX [IX_TepLuuTru_StudioId] ON [TepLuuTru] ([StudioId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    UPDATE d SET [CauHinhGoi] = (
        SELECT p.[Id],p.[TenGoi],p.[MoTa],p.[SoAlbumToiDaMoiThang],p.[SoAnhToiDaMoiAlbum],
            p.[SoNgayLuuToiDa],p.[ChoPhepTimKhuonMat],CAST(1 AS bit) AS [DangHoatDong],
            p.[GiaDichVu],p.[SoNgayHieuLuc],p.[DungLuongToiDaBytes],p.[SoAlbumHoatDongToiDa],
            p.[SoAnhQuetKhuonMatMoiThang],p.[SoLuotTimKhuonMatMoiThang]
        FOR JSON PATH, WITHOUT_ARRAY_WRAPPER, INCLUDE_NULL_VALUES
    ) FROM [DangKyGoi] d JOIN [GoiDichVu] p ON p.[Id]=d.[GoiDichVuId]
    WHERE d.[CauHinhGoi] IS NULL AND p.[DangHoatDong]=1;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261015000513_MoRongGoiDichVuVaHanMuc'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261015000513_MoRongGoiDichVuVaHanMuc', N'8.0.30');
END;
GO

COMMIT;
GO

