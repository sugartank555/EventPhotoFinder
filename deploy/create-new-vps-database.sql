:ON ERROR EXIT
-- Run on the VPS SQL Server Express instance. Creates a database only if absent.
-- Does not delete or replace an existing database.
USE [master];
GO
IF CAST(SERVERPROPERTY('InstanceName') AS nvarchar(128)) <> N'SQLEXPRESS'
    THROW 51000, 'Connect to the VPS SQLEXPRESS instance before running this script.', 1;
IF DB_ID(N'EventPhotoFinderDb') IS NULL
    EXEC(N'CREATE DATABASE [EventPhotoFinderDb]');
GO
USE [EventPhotoFinderDb];
GO
IF EXISTS (SELECT 1 FROM sys.tables WHERE is_ms_shipped=0)
   AND OBJECT_ID(N'dbo.__EFMigrationsHistory') IS NULL
    THROW 51000, 'Database contains existing tables without migration history. No tables were removed.', 1;
GO
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE TABLE [GoiDichVu] (
        [Id] int NOT NULL IDENTITY,
        [TenGoi] nvarchar(100) NOT NULL,
        [MoTa] nvarchar(1000) NULL,
        [SoAlbumToiDaMoiThang] int NOT NULL,
        [SoAnhToiDaMoiAlbum] int NOT NULL,
        [SoNgayLuuToiDa] int NOT NULL,
        [ChoPhepTimKhuonMat] bit NOT NULL,
        [DangHoatDong] bit NOT NULL,
        CONSTRAINT [PK_GoiDichVu] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE TABLE [NguoiDung] (
        [Id] int NOT NULL IDENTITY,
        [HoTen] nvarchar(150) NOT NULL,
        [Email] nvarchar(256) NOT NULL,
        [MatKhauMaHoa] nvarchar(max) NOT NULL,
        [VaiTro] int NOT NULL,
        [DangHoatDong] bit NOT NULL,
        [NgayTao] datetime2 NOT NULL,
        [LanDangNhapCuoi] datetime2 NULL,
        [PhienBanXacThuc] int NOT NULL,
        CONSTRAINT [PK_NguoiDung] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE TABLE [Studio] (
        [Id] int NOT NULL IDENTITY,
        [TenStudio] nvarchar(150) NOT NULL,
        [ThongTinLienHe] nvarchar(500) NULL,
        [DuongDanLogo] nvarchar(500) NULL,
        [NguoiDungId] int NOT NULL,
        [NgayTao] datetime2 NOT NULL,
        CONSTRAINT [PK_Studio] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Studio_NguoiDung_NguoiDungId] FOREIGN KEY ([NguoiDungId]) REFERENCES [NguoiDung] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE TABLE [DangKyGoi] (
        [Id] int NOT NULL IDENTITY,
        [StudioId] int NOT NULL,
        [GoiDichVuId] int NOT NULL,
        [NgayBatDau] datetime2 NOT NULL,
        [NgayHetHan] datetime2 NOT NULL,
        [TrangThai] int NOT NULL,
        [NgayTao] datetime2 NOT NULL,
        CONSTRAINT [PK_DangKyGoi] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DangKyGoi_GoiDichVu_GoiDichVuId] FOREIGN KEY ([GoiDichVuId]) REFERENCES [GoiDichVu] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_DangKyGoi_Studio_StudioId] FOREIGN KEY ([StudioId]) REFERENCES [Studio] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE TABLE [Album] (
        [Id] int NOT NULL IDENTITY,
        [StudioId] int NOT NULL,
        [TenAlbum] nvarchar(200) NOT NULL,
        [MoTa] nvarchar(2000) NULL,
        [NgayDienRa] datetime2 NOT NULL,
        [MaThuMucDrive] nvarchar(200) NOT NULL,
        [LinkThuMucDrive] nvarchar(2000) NOT NULL,
        [KhoaTaiNguyenDrive] nvarchar(500) NULL,
        [AnhBiaId] int NULL,
        [MaChiaSeMaHoa] nvarchar(128) NOT NULL,
        [MatKhauAlbumMaHoa] nvarchar(max) NULL,
        [ChoPhepTaiAnh] bit NOT NULL,
        [ChoPhepXemTatCaAnh] bit NOT NULL,
        [NgayHetHan] datetime2 NOT NULL,
        [TrangThai] int NOT NULL,
        [NgayTao] datetime2 NOT NULL,
        [NgayCapNhat] datetime2 NOT NULL,
        CONSTRAINT [PK_Album] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Album_Studio_StudioId] FOREIGN KEY ([StudioId]) REFERENCES [Studio] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE TABLE [HinhAnh] (
        [Id] int NOT NULL IDENTITY,
        [AlbumId] int NOT NULL,
        [MaTepDrive] nvarchar(200) NOT NULL,
        [KhoaTaiNguyenDrive] nvarchar(500) NULL,
        [TenTepGoc] nvarchar(500) NOT NULL,
        [LoaiTep] nvarchar(100) NOT NULL,
        [KichThuocTep] bigint NOT NULL,
        [NgaySuaNguon] datetime2 NULL,
        [MaKiemTraNguon] nvarchar(200) NULL,
        [PhienBanNguon] nvarchar(200) NULL,
        [DuongDanAnhNho] nvarchar(1000) NULL,
        [DuongDanAnhXemTruoc] nvarchar(1000) NULL,
        [ChieuRong] int NOT NULL,
        [ChieuCao] int NOT NULL,
        [SoKhuonMat] int NOT NULL,
        [TrangThaiNhapAnh] int NOT NULL,
        [TrangThaiNhanDien] int NOT NULL,
        [MaLoi] nvarchar(100) NULL,
        [NoiDungLoi] nvarchar(2000) NULL,
        [NgayTao] datetime2 NOT NULL,
        [NgayXuLy] datetime2 NULL,
        CONSTRAINT [PK_HinhAnh] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_HinhAnh_Album_AlbumId] FOREIGN KEY ([AlbumId]) REFERENCES [Album] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE TABLE [CongViecNen] (
        [Id] bigint NOT NULL IDENTITY,
        [AlbumId] int NOT NULL,
        [HinhAnhId] int NULL,
        [LoaiCongViec] int NOT NULL,
        [TrangThai] int NOT NULL,
        [SoLanThu] int NOT NULL,
        [SoLanThuToiDa] int NOT NULL,
        [TienDo] int NOT NULL,
        [LanThuTiepTheo] datetime2 NULL,
        [ThoiDiemHetHanKhoa] datetime2 NULL,
        [MaWorker] nvarchar(100) NULL,
        [MaLoi] nvarchar(100) NULL,
        [NoiDungLoi] nvarchar(2000) NULL,
        [NgayTao] datetime2 NOT NULL,
        [NgayBatDau] datetime2 NULL,
        [NgayHoanThanh] datetime2 NULL,
        CONSTRAINT [PK_CongViecNen] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_CongViecNen_Album_AlbumId] FOREIGN KEY ([AlbumId]) REFERENCES [Album] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_CongViecNen_HinhAnh_HinhAnhId] FOREIGN KEY ([HinhAnhId]) REFERENCES [HinhAnh] ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE TABLE [KhuonMatAnh] (
        [Id] bigint NOT NULL IDENTITY,
        [HinhAnhId] int NOT NULL,
        [ToaDoX] real NOT NULL,
        [ToaDoY] real NOT NULL,
        [ChieuRongKhuonMat] real NOT NULL,
        [ChieuCaoKhuonMat] real NOT NULL,
        [VectorKhuonMat] varbinary(max) NOT NULL,
        [SoChieuVector] int NOT NULL,
        [TenModel] nvarchar(150) NOT NULL,
        [PhienBanModel] nvarchar(100) NOT NULL,
        [PhienBanQuyTrinh] nvarchar(100) NOT NULL,
        [DiemChatLuong] real NULL,
        [ConHieuLuc] bit NOT NULL,
        [NgayTao] datetime2 NOT NULL,
        CONSTRAINT [PK_KhuonMatAnh] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_KhuonMatAnh_HinhAnh_HinhAnhId] FOREIGN KEY ([HinhAnhId]) REFERENCES [HinhAnh] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Album_AnhBiaId] ON [Album] ([AnhBiaId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Album_MaChiaSeMaHoa] ON [Album] ([MaChiaSeMaHoa]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Album_StudioId_NgayTao] ON [Album] ([StudioId], [NgayTao]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CongViecNen_AlbumId] ON [CongViecNen] ([AlbumId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CongViecNen_HinhAnhId] ON [CongViecNen] ([HinhAnhId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CongViecNen_TrangThai_LanThuTiepTheo] ON [CongViecNen] ([TrangThai], [LanThuTiepTheo]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_CongViecNen_TrangThai_ThoiDiemHetHanKhoa] ON [CongViecNen] ([TrangThai], [ThoiDiemHetHanKhoa]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DangKyGoi_GoiDichVuId] ON [DangKyGoi] ([GoiDichVuId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DangKyGoi_StudioId] ON [DangKyGoi] ([StudioId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_HinhAnh_AlbumId_MaTepDrive] ON [HinhAnh] ([AlbumId], [MaTepDrive]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_KhuonMatAnh_HinhAnhId] ON [KhuonMatAnh] ([HinhAnhId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_NguoiDung_Email] ON [NguoiDung] ([Email]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Studio_NguoiDungId] ON [Studio] ([NguoiDungId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    ALTER TABLE [Album] ADD CONSTRAINT [FK_Album_HinhAnh_AnhBiaId] FOREIGN KEY ([AnhBiaId]) REFERENCES [HinhAnh] ([Id]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009085545_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261009085545_InitialCreate', N'8.0.30');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261009090842_TaoCauTrucDatabase'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261009090842_TaoCauTrucDatabase', N'8.0.30');
END;
GO

COMMIT;
GO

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


SELECT name AS ApplicationTable FROM sys.tables WHERE is_ms_shipped=0 AND name <> '__EFMigrationsHistory' ORDER BY name;
PRINT N'EventPhotoFinderDb schema is ready.';
GO