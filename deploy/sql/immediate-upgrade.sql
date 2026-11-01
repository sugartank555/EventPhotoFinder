BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101080538_XacNhanNangCapNgay'
)
BEGIN
    ALTER TABLE [YeuCauDangKyGoi] ADD [GoiThayTheId] int NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101080538_XacNhanNangCapNgay'
)
BEGIN
    ALTER TABLE [YeuCauDangKyGoi] ADD [NgayKhachXacNhan] datetime2 NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261101080538_XacNhanNangCapNgay'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261101080538_XacNhanNangCapNgay', N'8.0.30');
END;
GO

COMMIT;
GO

