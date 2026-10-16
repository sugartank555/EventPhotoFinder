using EventPhotoFinder.Services.FaceRecognition;
using EventPhotoFinder.Areas.Photographer.ViewModels;
using System.Data;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Photographer;
using Microsoft.EntityFrameworkCore;
namespace EventPhotoFinder.Services.GoogleDrive;

public sealed class DriveImportService(UngDungDbContext db, IGoogleDriveClient drive, DrivePreviewStorage storage, PhotographerAlbumService albums, Microsoft.Extensions.Options.IOptions<FaceRecognitionOptions>? faceOptions = null)
{
    public async Task<bool> ProcessNextAsync(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var candidates = db.CongViecNens.Where(x => (x.LoaiCongViec == LoaiCongViec.NhapAnhTuDrive || x.LoaiCongViec == LoaiCongViec.DongBoDrive) &&
            ((x.TrangThai == TrangThaiCongViec.ChoXuLy && (x.LanThuTiepTheo == null || x.LanThuTiepTheo <= now)) ||
            (x.TrangThai == TrangThaiCongViec.DangChay && x.ThoiDiemHetHanKhoa < now)));
        var id = await candidates.OrderBy(x => x.Id).Select(x => (long?)x.Id).FirstOrDefaultAsync(ct);
        if (id == null) return false;
        var worker = Guid.NewGuid().ToString("N");
        if (await candidates.Where(x => x.Id == id).ExecuteUpdateAsync(s => s.SetProperty(x => x.TrangThai, TrangThaiCongViec.DangChay)
            .SetProperty(x => x.MaWorker, worker).SetProperty(x => x.ThoiDiemHetHanKhoa, now.AddMinutes(5)), ct) != 1) return true;
        var job = await db.CongViecNens.SingleAsync(x => x.Id == id, ct);
        try
        {
            if (job.SoLanThu >= job.SoLanThuToiDa) throw new DriveException("ATTEMPTS_EXHAUSTED", "Đã hết số lần tải thử. Vui lòng liên hệ quản trị viên.");
            job.SoLanThu++; job.NgayBatDau = now; job.MaLoi = null; job.NoiDungLoi = null;
            await db.SaveChangesAsync(ct);
            var album = await db.Albums.AsNoTracking().SingleAsync(x => x.Id == job.AlbumId, ct);
            if (!PhotographerUi.ConHieuLuc(album)) throw new DriveException("ALBUM_INACTIVE", "Album đã hết hạn hoặc đang xóa.");
            var plan = await albums.ActivePlanAsync(album.StudioId, ct) ?? throw new DriveException("PLAN_INACTIVE", "Gói dịch vụ đã hết hiệu lực.");

            await CommitAsync(job, worker, async a => { a.TrangThai = TrangThaiAlbum.DangNhapAnh; await Task.CompletedTask; }, ct);
            var errors = 0; var capped = false; var found = false;
            var seenFiles = new HashSet<string>(StringComparer.Ordinal);
            foreach (var source in DriveFolderSelection.Sources(album))
            {
                await drive.CheckFolderAsync(source.Id, source.ResourceKey, ct);
                string? token = null; var tokens = new HashSet<string>();
                do
                {
                    var listedPage = await drive.ListAsync(source.Id, source.ResourceKey, token, ct);
                    var page = new DrivePage(listedPage.Images.Where(f => seenFiles.Add(f.Id)).ToList(), listedPage.NextPageToken);
                    var fileIds = page.Images.Select(f => f.Id).Distinct().ToArray();
                    var known = await db.HinhAnhs.AsNoTracking().Where(x => x.AlbumId == album.Id && fileIds.Contains(x.MaTepDrive)).ToDictionaryAsync(x => x.MaTepDrive, ct);
                    var photoCount = await db.HinhAnhs.CountAsync(x => x.AlbumId == album.Id, ct);
                    var thumbnailChecks = 0;
                    // Publish small Drive thumbnails before downloading any full-size file on this page.
                    foreach (var file in page.Images)
                    {
                        if (++thumbnailChecks % 10 == 0 && job.ThoiDiemHetHanKhoa <= DateTime.UtcNow.AddMinutes(4))
                            await CommitAsync(job, worker, _ => Task.CompletedTask, ct);
                        known.TryGetValue(file.Id, out var existing);
                        if (job.HinhAnhId != null && existing?.Id != job.HinhAnhId) continue;
                        if (SameSource(existing, file) && (existing!.DuongDanAnhNho != null || existing.DuongDanAnhXemTruoc != null && existing.TrangThaiNhapAnh == TrangThaiXuLy.HoanThanh)) continue;
                        if (existing == null && photoCount >= plan.GoiDichVu.SoAnhToiDaMoiAlbum) continue;
                        var bytes = await drive.DownloadThumbnailAsync(file, ct);
                        if (bytes == null) continue;
                        StoredDrivePreview small;
                        try { small = await storage.SaveAsync(album.Id, bytes, ct, keepOriginal: false); }
                        catch (DriveException) { continue; }
                        HinhAnh? published = null;
                        try
                        {
                            await CommitAsync(job, worker, async a => {
                                var current = await db.HinhAnhs.SingleOrDefaultAsync(x => x.AlbumId == album.Id && x.MaTepDrive == file.Id, ct);
                                if (current == null) { current = new HinhAnh { AlbumId = album.Id, MaTepDrive = file.Id }; db.HinhAnhs.Add(current); }
                                else if (!SameSource(current, file)) await db.KhuonMatAnhs.Where(x => x.HinhAnhId == current.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.ConHieuLuc, false), ct);
                                current.TenTepGoc = file.Name[..Math.Min(500,file.Name.Length)]; current.LoaiTep = file.MimeType;
                                current.KhoaTaiNguyenDrive = file.ResourceKey; current.KichThuocTep = file.Size;
                                current.PhienBanNguon = file.Version; current.MaKiemTraNguon = file.Checksum; current.NgaySuaNguon = file.ModifiedTime;
                                current.TrangThaiNhapAnh = TrangThaiXuLy.ChoXuLy; current.TrangThaiNhanDien = TrangThaiXuLy.ChoXuLy;
                                current.SoKhuonMat = 0; current.MaLoi = null; current.NoiDungLoi = null;
                                current.DuongDanAnhNho = small.Thumbnail; current.DuongDanAnhXemTruoc = null;
                                current.ChieuRong = small.Width; current.ChieuCao = small.Height; published = current;
                            }, ct);
                        }
                        catch { await storage.DeleteAsync(small.Thumbnail); throw; }
                        if (existing == null) photoCount++;
                        known[file.Id] = published!;
                        await storage.DeleteAsync(existing?.DuongDanAnhNho); await storage.DeleteAsync(existing?.DuongDanAnhXemTruoc);
                    }
                    foreach (var file in page.Images)
                    {
                        known.TryGetValue(file.Id, out var photo);
                        var oldThumbnail = photo?.DuongDanAnhNho;
                        var oldOriginal = photo?.DuongDanAnhXemTruoc;
                        var wasImported = photo?.TrangThaiNhapAnh == TrangThaiXuLy.HoanThanh && SameSource(photo,file);
                        if (job.HinhAnhId != null && photo?.Id != job.HinhAnhId) continue;
                        found = true;
                        if (photo == null && photoCount >= plan.GoiDichVu.SoAnhToiDaMoiAlbum) { capped = true; continue; }
                        if (photo?.TrangThaiNhapAnh == TrangThaiXuLy.HoanThanh && SameSource(photo, file) && photo.DuongDanAnhXemTruoc != null && photo.DuongDanAnhNho?.EndsWith("-grid-v4.jpg") == true) continue;
                        if (job.ThoiDiemHetHanKhoa <= DateTime.UtcNow.AddMinutes(4)) await CommitAsync(job, worker, _ => Task.CompletedTask, ct);
                        StoredDrivePreview? preview = null; DriveException? error = null;
                        string? reusedOriginal = null;
                        try {
                            using var imageTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                            imageTimeout.CancelAfter(TimeSpan.FromSeconds(240));
                            var bytes = SameSource(photo, file)
                                ? await storage.ReadOriginalAsync(photo!.DuongDanAnhXemTruoc,imageTimeout.Token) : null;
                            if (bytes != null) reusedOriginal = photo!.DuongDanAnhXemTruoc;
                            bytes ??= await drive.DownloadAsync(file, imageTimeout.Token);
                            preview = await storage.SaveAsync(album.Id, bytes, imageTimeout.Token, existingOriginal: reusedOriginal);
                        }
                        catch (DriveException ex) when (!ex.Transient) { error = ex; errors++; }
                        try
                        {
                            await CommitAsync(job, worker, async a => {
                                var current = await db.HinhAnhs.SingleOrDefaultAsync(x => x.AlbumId == album.Id && x.MaTepDrive == file.Id, ct);
                                if (current == null) { current = new HinhAnh { AlbumId = album.Id, MaTepDrive = file.Id }; db.HinhAnhs.Add(current); }
                                else if (!SameSource(current, file)) await db.KhuonMatAnhs.Where(x => x.HinhAnhId == current.Id).ExecuteUpdateAsync(s => s.SetProperty(x => x.ConHieuLuc, false), ct);
                                current.TenTepGoc = file.Name[..Math.Min(500,file.Name.Length)]; current.LoaiTep = file.MimeType;
                                current.KhoaTaiNguyenDrive = file.ResourceKey; current.KichThuocTep = file.Size;
                                current.PhienBanNguon = file.Version; current.MaKiemTraNguon = file.Checksum; current.NgaySuaNguon = file.ModifiedTime;
                                current.TrangThaiNhapAnh = error == null ? TrangThaiXuLy.HoanThanh : TrangThaiXuLy.ThatBai;
                                if (!wasImported) { current.TrangThaiNhanDien = TrangThaiXuLy.ChoXuLy; current.SoKhuonMat = 0; } current.NgayXuLy = DateTime.UtcNow;
                                current.MaLoi = error?.Code; current.NoiDungLoi = error?.Message;
                                current.DuongDanAnhNho = preview?.Thumbnail ?? current.DuongDanAnhNho; current.DuongDanAnhXemTruoc = preview?.Preview;
                                current.ChieuRong = preview?.Width ?? 0; current.ChieuCao = preview?.Height ?? 0;
                                if (error == null && current.TrangThaiNhanDien != TrangThaiXuLy.HoanThanh && faceOptions?.Value.AutoScan == true && plan.GoiDichVu.ChoPhepTimKhuonMat &&
                                    !await db.CongViecNens.AnyAsync(x => x.HinhAnhId == current.Id && x.LoaiCongViec == LoaiCongViec.XuLyKhuonMat && (x.TrangThai == TrangThaiCongViec.ChoXuLy || x.TrangThai == TrangThaiCongViec.DangChay),ct))
                                    db.CongViecNens.Add(new CongViecNen { AlbumId = album.Id, HinhAnh = current, LoaiCongViec = LoaiCongViec.XuLyKhuonMat });
                            }, ct);
                        }
                        catch { if (preview != null) { await storage.DeleteAsync(preview.Thumbnail); if (reusedOriginal == null) await storage.DeleteAsync(preview.Preview); } throw; }
                        if (photo == null) photoCount++;
                        if (preview != null) { if (oldThumbnail != preview.Thumbnail) await storage.DeleteAsync(oldThumbnail); if (oldOriginal != preview.Preview) await storage.DeleteAsync(oldOriginal); }
                    }
                    token = page.NextPageToken;
                    if (token != null && !tokens.Add(token)) throw new DriveException("DRIVE_PAGINATION", "Drive trả về trang dữ liệu lặp lại. Hãy thử đồng bộ lại.");
                    await CommitAsync(job, worker, _ => Task.CompletedTask, ct);
                } while (token != null);
            }
            if (job.HinhAnhId != null && !found) throw new DriveException("DRIVE_FILE_MISSING", "Ảnh không còn nằm trong thư mục Drive.");
            await CommitAsync(job, worker, async a => {
                a.TrangThai = TrangThaiAlbum.SanSangMotPhan;
                job.TrangThai = TrangThaiCongViec.HoanThanh; job.TienDo = 100; job.NgayHoanThanh = DateTime.UtcNow;
                job.NoiDungLoi = capped ? "Đã đạt giới hạn ảnh của gói. Một số ảnh chưa được nhập." : errors > 0 ? $"Có {errors} ảnh tải lỗi. Mở danh sách ảnh lỗi để kiểm tra." : !found ? "Thư mục chưa có ảnh JPEG/PNG ở cấp trực tiếp." : null;
                await Task.CompletedTask;
            }, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            db.ChangeTracker.Clear();
            var error = DriveImportFailures.Classify(ex);
            var retry = error.Transient && job.SoLanThu < job.SoLanThuToiDa;
            var retryAt = DateTime.UtcNow.AddSeconds(Math.Min(300, 15 * Math.Pow(2, job.SoLanThu - 1)) + Random.Shared.Next(0, 6));
            await using var failureTx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            if (db.Database.IsSqlServer()) await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r = sys.sp_getapplock @Resource={"photographer:album:" + job.AlbumId}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r < 0 THROW 51000, 'Operation lock unavailable', 1;", ct);
            var changed = await db.CongViecNens.Where(x => x.Id == id && x.MaWorker == worker && x.TrangThai == TrangThaiCongViec.DangChay)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.TrangThai, retry ? TrangThaiCongViec.ChoXuLy : TrangThaiCongViec.ThatBai)
                .SetProperty(x => x.MaLoi, error.Code).SetProperty(x => x.NoiDungLoi, error.Message)
                .SetProperty(x => x.LanThuTiepTheo, retryAt)
                .SetProperty(x => x.ThoiDiemHetHanKhoa, (DateTime?)null).SetProperty(x => x.MaWorker, (string?)null)
                .SetProperty(x => x.NgayHoanThanh, retry ? (DateTime?)null : DateTime.UtcNow), ct);
            if (changed == 1 && !retry)
            {
                var hasPhotos = await db.HinhAnhs.AnyAsync(x => x.AlbumId == job.AlbumId && x.TrangThaiNhapAnh == TrangThaiXuLy.HoanThanh, ct);
                await db.Albums.Where(x => x.Id == job.AlbumId && x.TrangThai != TrangThaiAlbum.DangXoa && x.NgayHetHan > DateTime.UtcNow)
                    .ExecuteUpdateAsync(s => s.SetProperty(x => x.TrangThai, hasPhotos ? TrangThaiAlbum.SanSangMotPhan : TrangThaiAlbum.ThatBai), ct);
            }
            await failureTx.CommitAsync(ct);
        }
        return true;
    }
    internal static bool SameSource(HinhAnh? photo, DriveImage file) => photo != null &&
        (file.Version != null ? photo.PhienBanNguon == file.Version :
         file.Checksum != null ? photo.MaKiemTraNguon == file.Checksum :
         file.ModifiedTime != null && photo.NgaySuaNguon == file.ModifiedTime && photo.KichThuocTep == file.Size);

    private async Task CommitAsync(CongViecNen job, string worker, Func<Album, Task> update, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        if (db.Database.IsSqlServer()) await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r = sys.sp_getapplock @Resource={"photographer:album:" + job.AlbumId}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r < 0 THROW 51000, 'Operation lock unavailable', 1;", ct);
        await db.Entry(job).ReloadAsync(ct);
        var album = await db.Albums.SingleAsync(x => x.Id == job.AlbumId, ct);
        await db.Entry(album).ReloadAsync(ct);
        if (job.MaWorker != worker || job.TrangThai != TrangThaiCongViec.DangChay || !PhotographerUi.ConHieuLuc(album)) throw new DriveException("IMPORT_STOPPED", "Tác vụ đã dừng hoặc album không còn hiệu lực.");
        await update(album); album.NgayCapNhat = DateTime.UtcNow;
        job.ThoiDiemHetHanKhoa = job.TrangThai == TrangThaiCongViec.DangChay ? DateTime.UtcNow.AddMinutes(5) : null;
        if (job.TrangThai != TrangThaiCongViec.DangChay) job.MaWorker = null;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        db.ChangeTracker.Clear(); db.Entry(job).State = EntityState.Unchanged;
    }
}
public sealed class DriveImportWorker(IServiceScopeFactory scopes, ILogger<DriveImportWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try { using var scope = scopes.CreateScope(); if (await scope.ServiceProvider.GetRequiredService<DriveImportService>().ProcessNextAsync(stoppingToken)) continue; }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Không chạy được bộ nhập ảnh Drive."); }
            await Task.Delay(TimeSpan.FromMilliseconds(500), stoppingToken);
        }
    }
}









