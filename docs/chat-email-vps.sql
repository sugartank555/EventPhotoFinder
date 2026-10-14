USE [EventPhotoFinderDb];
GO
SET XACT_ABORT ON;
BEGIN TRY
    BEGIN TRANSACTION;
    IF NOT EXISTS (
        SELECT 1 FROM [dbo].[__EFMigrationsHistory]
        WHERE [MigrationId] = N'20261014050607_ThongBaoEmailChat'
    )
    BEGIN
        IF OBJECT_ID(N'dbo.TinNhanChat', N'U') IS NULL
            THROW 51000, N'Can cap nhat bang live chat TinNhanChat truoc.', 1;

        ALTER TABLE [dbo].[TinNhanChat] ADD
            [EmailChoGui] bit NOT NULL DEFAULT CAST(0 AS bit),
            [EmailDaGuiLuc] datetime2 NULL,
            [EmailSoLanThu] int NOT NULL DEFAULT 0,
            [EmailThuLaiLuc] datetime2 NULL;

        EXEC sys.sp_executesql N'CREATE INDEX [IX_TinNhanChat_EmailChoGui_EmailThuLaiLuc]
            ON [dbo].[TinNhanChat] ([EmailChoGui], [EmailThuLaiLuc]);';

        INSERT INTO [dbo].[__EFMigrationsHistory] ([MigrationId], [ProductVersion])
        VALUES (N'20261014050607_ThongBaoEmailChat', N'8.0.30');
        PRINT N'Da cap nhat thong bao email chat.';
    END
    ELSE PRINT N'Thong bao email chat da duoc cap nhat truoc do.';
    COMMIT TRANSACTION;
END TRY
BEGIN CATCH
    IF @@TRANCOUNT > 0 ROLLBACK TRANSACTION;
    THROW;
END CATCH;
GO