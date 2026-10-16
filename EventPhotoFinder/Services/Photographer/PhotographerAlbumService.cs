using System.Data;
using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Services.Photographer;
public sealed class PhotographerAlbumService(UngDungDbContext db, ShareLinkService links)
{
    public Task<DangKyGoi?> ActivePlanAsync(int studioId, CancellationToken ct) => PlanSnapshot.ActiveAsync(db,studioId,ct);
    public PlanQuotaService Quotas => new(db);
    public Task<int> MonthlyCountAsync(int studioId, CancellationToken ct) => db.Albums.CountAsync(x => x.StudioId == studioId && x.NgayTao >= PhotographerUi.DauThangUtc, ct);
    public async Task FillFormAsync(AlbumVM model, int studioId, DateTime createdAt, CancellationToken ct)
    {
        model.Goi = await ActivePlanAsync(studioId, ct);
        model.AlbumThangNay = await MonthlyCountAsync(studioId, ct);
        model.NgayHetHanToiDa = model.Goi == null ? null : MaxExpiryDate(createdAt, model.Goi.GoiDichVu.SoNgayLuuToiDa);
    }
    public static DateTime MaxExpiryDate(DateTime createdAt, int days) => createdAt.AddHours(7).Date.AddDays(Math.Clamp(days, 1, 36500) - 1);
    private static void ApplyForm(Album album, AlbumVM form)
    {
        album.TenAlbum = form.TenAlbum.Trim(); album.MoTa = form.MoTa?.Trim();
        album.NgayDienRa = DateTime.SpecifyKind(form.NgayDienRa.Date.AddHours(-7), DateTimeKind.Utc);
        album.NgayHetHan = PhotographerUi.CuoiNgayUtc(form.NgayHetHan);
        album.ChoPhepTaiAnh = form.ChoPhepTaiAnh; album.ChoPhepXemTatCaAnh = form.ChoPhepXemTatCaAnh;
        if (form.XoaMatKhau) album.MatKhauAlbumMaHoa = null;
        else if (!string.IsNullOrWhiteSpace(form.MatKhauAlbum)) album.MatKhauAlbumMaHoa = new PasswordHasher<Album>().HashPassword(album, form.MatKhauAlbum);
        album.NgayCapNhat = DateTime.UtcNow;
    }
    private static void ValidateForm(AlbumVM form, DateTime createdAt, DangKyGoi plan)
    {
        if (string.IsNullOrWhiteSpace(form.TenAlbum)) throw new PhotographerException("Vui lòng nhập tên album.");
        if (form.NgayDienRa.Year < 1900 || form.NgayDienRa.Year > 2100) throw new PhotographerException("Ngày sự kiện không hợp lệ.");
        if (form.NgayHetHan.Date < PhotographerUi.HomNay) throw new PhotographerException("Ngày hết hạn không được trước hôm nay.");
        if (form.NgayHetHan.Date > MaxExpiryDate(createdAt, plan.GoiDichVu.SoNgayLuuToiDa)) throw new PhotographerException("Ngày hết hạn vượt thời gian lưu tối đa của gói, tính từ ngày tạo album.");
        if (!form.ChoPhepXemTatCaAnh && !plan.GoiDichVu.ChoPhepTimKhuonMat) throw new PhotographerException("Gói hiện tại không có tìm khuôn mặt. Hãy bật xem toàn bộ album để khách có thể xem ảnh.");
        if (form.XoaMatKhau && !string.IsNullOrWhiteSpace(form.MatKhauAlbum)) throw new PhotographerException("Chỉ chọn bỏ mật khẩu hoặc nhập mật khẩu mới.");
    }
    // Each state-changing operation serializes per studio or album on SQL Server.
    private async Task LockAsync(string resource, CancellationToken ct)
    {
        if (db.Database.IsSqlServer())
            await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r = sys.sp_getapplock @Resource={resource}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r < 0 THROW 51000, 'Operation lock unavailable', 1;", ct);
    }
    public async Task<int> CreateAsync(int studioId, AlbumVM form, CancellationToken ct)
    {
        if (!ShareLinkService.TryParseDrive(form.LinkThuMucDrive, out var folder, out var resourceKey)) throw new PhotographerException("Link phải trỏ tới thư mục https://drive.google.com/drive/folders/... hợp lệ.");
        if ((!form.IncludeDriveRoot || form.SelectedDriveFolderIds.Count > 0) && form.VerifiedDriveFolders == null)
            throw new PhotographerException("Cần xác minh các thư mục đã chọn trước khi tạo album.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAsync($"photographer:studio:{studioId}", ct);
        var plan = await ActivePlanAsync(studioId, ct) ?? throw new PhotographerException("Studio chưa có gói dịch vụ còn hiệu lực. Vui lòng liên hệ quản trị viên.");
        if (await MonthlyCountAsync(studioId, ct) >= plan.GoiDichVu.SoAlbumToiDaMoiThang) throw new PhotographerException("Studio đã sử dụng hết số album được tạo trong tháng này.");
        if(plan.GoiDichVu.SoAlbumHoatDongToiDa is int maxActive && await Quotas.ActiveAlbumCountAsync(studioId,ct)>=maxActive)
            throw new PhotographerException("Studio đã đạt giới hạn album đang hoạt động của gói. Hãy giải phóng album hoặc nâng gói.");
        var album = new Album { StudioId = studioId, MaThuMucDrive = folder, KhoaTaiNguyenDrive = resourceKey, LinkThuMucDrive = form.LinkThuMucDrive.Trim() };
        album.ThuMucDriveDaChonJson = form.VerifiedDriveFolders == null ? null : System.Text.Json.JsonSerializer.Serialize(form.VerifiedDriveFolders);
        ValidateForm(form, album.NgayTao, plan); ApplyForm(album, form); links.Rotate(album);
        album.DanhSachCongViec.Add(new CongViecNen { LoaiCongViec = LoaiCongViec.NhapAnhTuDrive });
        db.Albums.Add(album);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return album.Id;
    }
    private async Task<Album> OwnedAsync(int studioId, int id, CancellationToken ct) => await db.Albums.SingleOrDefaultAsync(x => x.StudioId == studioId && x.Id == id, ct) ?? throw new PhotographerException("Không tìm thấy album trong studio của bạn.");
    private static void RequireActive(Album album)
    {
        if (!PhotographerUi.ConHieuLuc(album)) throw new PhotographerException("Album đã hết hạn hoặc đang xóa, không thể thực hiện thao tác này.");
    }
    public async Task EditAsync(int studioId, int id, AlbumVM form, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAsync($"photographer:album:{id}", ct);
        var album = await OwnedAsync(studioId, id, ct); RequireActive(album);
        var plan = await ActivePlanAsync(studioId, ct) ?? throw new PhotographerException("Cần gói dịch vụ còn hiệu lực để thay đổi album.");
        ValidateForm(form, album.NgayTao, plan); ApplyForm(album, form);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task QueueSyncAsync(int studioId, int id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAsync($"photographer:album:{id}", ct);
        var album = await OwnedAsync(studioId, id, ct); RequireActive(album);
        var plan = await ActivePlanAsync(studioId, ct) ?? throw new PhotographerException("Cần gói dịch vụ còn hiệu lực để đồng bộ ảnh.");
        // The importer must apply the photo cap to NEW files; syncing changed existing files remains allowed.
        if (await db.CongViecNens.AnyAsync(x => x.AlbumId == id && (x.TrangThai == TrangThaiCongViec.ChoXuLy || x.TrangThai == TrangThaiCongViec.DangChay), ct))
            throw new PhotographerException("Album đang có tác vụ chờ hoặc đang chạy. Vui lòng đợi tác vụ hiện tại hoàn thành.");
        db.CongViecNens.Add(new CongViecNen { AlbumId = id, LoaiCongViec = LoaiCongViec.DongBoDrive });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task RotateAsync(int studioId, int id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAsync($"photographer:album:{id}", ct);
        var album = await OwnedAsync(studioId, id, ct); RequireActive(album); links.Rotate(album);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task SetShareSlugAsync(int studioId, int id, string? suffix, CancellationToken ct)
    {
        suffix = suffix?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(suffix)) suffix = null;
        if (suffix != null && !ShareLinkService.IsCustomSlug(suffix))
            throw new PhotographerException("Đuôi link cần 3–80 ký tự, chỉ gồm chữ không dấu, số và dấu gạch ngang; bắt đầu và kết thúc bằng chữ hoặc số. Không dùng chuỗi mã chia sẻ 64 ký tự.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAsync($"photographer:album:{id}", ct);
        if (suffix != null) await LockAsync($"photographer:share-slug:{suffix}", ct);
        var album = await OwnedAsync(studioId, id, ct);
        RequireActive(album);
        if (album.DuoiLinkChiaSe == suffix) return;
        if (suffix != null && await db.Albums.AnyAsync(x => x.Id != id && x.DuoiLinkChiaSe == suffix, ct))
            throw new PhotographerException("Đuôi link này đã được sử dụng. Vui lòng chọn tên khác.");
        links.Rotate(album);
        album.DuoiLinkChiaSe = suffix;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException ex) when (ex.InnerException is Microsoft.Data.SqlClient.SqlException { Number: 2601 or 2627 })
        {
            throw new PhotographerException("Đuôi link này đã được sử dụng. Vui lòng chọn tên khác.");
        }
        await tx.CommitAsync(ct);
    }
    public async Task SetCoverAsync(int studioId, int id, int photoId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAsync($"photographer:album:{id}", ct);
        var album = await OwnedAsync(studioId, id, ct); RequireActive(album);
        if (!await db.HinhAnhs.AnyAsync(x => x.AlbumId == id && x.Id == photoId && x.TrangThaiNhapAnh == TrangThaiXuLy.HoanThanh && x.DuongDanAnhNho != null, ct))
            throw new PhotographerException("Chỉ có thể chọn ảnh đã nhập thành công trong album này làm ảnh bìa.");
        album.AnhBiaId = photoId; album.NgayCapNhat = DateTime.UtcNow;
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task DeleteAsync(int studioId, int id, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAsync($"photographer:album:{id}", ct);
        var album = await OwnedAsync(studioId, id, ct);
        if (album.TrangThai == TrangThaiAlbum.DangXoa) return;
        album.TrangThai = TrangThaiAlbum.DangXoa; album.NgayCapNhat = DateTime.UtcNow;
        album.MaChiaSeBaoVe = null; album.MaChiaSeMaHoa = ShareLinkService.Hash(Guid.NewGuid().ToString()); album.AnhBiaId = null;
        var jobs = await db.CongViecNens.Where(x => x.AlbumId == id && (x.TrangThai == TrangThaiCongViec.ChoXuLy || x.TrangThai == TrangThaiCongViec.DangChay)).ToListAsync(ct);
        foreach (var job in jobs) { job.TrangThai = TrangThaiCongViec.DaHuy; job.MaWorker = null; job.ThoiDiemHetHanKhoa = null; job.NgayHoanThanh = DateTime.UtcNow; }
        await db.KhuonMatAnhs.Where(x => x.HinhAnh.AlbumId == id).ExecuteUpdateAsync(x => x.SetProperty(f => f.ConHieuLuc, false), ct);
        db.CongViecNens.Add(new CongViecNen { AlbumId = id, LoaiCongViec = LoaiCongViec.DonDepAlbum });
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task RetryPhotoAsync(int studioId, int photoId, CancellationToken ct)
    {
        var albumId = await db.HinhAnhs.Where(x => x.Id == photoId && x.Album.StudioId == studioId).Select(x => (int?)x.AlbumId).SingleOrDefaultAsync(ct)
            ?? throw new PhotographerException("Không tìm thấy ảnh trong studio của bạn.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAsync($"photographer:album:{albumId}", ct);
        var album = await OwnedAsync(studioId, albumId, ct); RequireActive(album);
        if (await ActivePlanAsync(studioId, ct) == null) throw new PhotographerException("Cần gói dịch vụ còn hiệu lực để xử lý lại ảnh.");
        var photo = await db.HinhAnhs.SingleAsync(x => x.Id == photoId && x.AlbumId == albumId, ct);
        if (photo.TrangThaiNhapAnh != TrangThaiXuLy.ThatBai && photo.TrangThaiNhanDien != TrangThaiXuLy.ThatBai) throw new PhotographerException("Ảnh không ở trạng thái lỗi.");
        var type = photo.TrangThaiNhapAnh == TrangThaiXuLy.ThatBai ? LoaiCongViec.NhapAnhTuDrive : LoaiCongViec.XuLyKhuonMat;
        if (await db.CongViecNens.AnyAsync(x => x.AlbumId == albumId && (x.HinhAnhId == photoId || x.HinhAnhId == null) && (x.TrangThai == TrangThaiCongViec.ChoXuLy || x.TrangThai == TrangThaiCongViec.DangChay), ct)) throw new PhotographerException("Ảnh hoặc album đã có tác vụ đang chờ xử lý.");
        var job = await db.CongViecNens.Where(x => x.HinhAnhId == photoId && x.LoaiCongViec == type).OrderByDescending(x => x.Id).FirstOrDefaultAsync(ct);
        if (job is { SoLanThu: var attempts, SoLanThuToiDa: var max } && attempts >= max) throw new PhotographerException("Đã hết số lần thử. Vui lòng liên hệ quản trị viên để kiểm tra nguồn ảnh.");
        if (job == null) db.CongViecNens.Add(new CongViecNen { AlbumId = albumId, HinhAnhId = photoId, LoaiCongViec = type });
        else ResetJob(job);
        await db.KhuonMatAnhs.Where(x => x.HinhAnhId == photoId).ExecuteUpdateAsync(x => x.SetProperty(f => f.ConHieuLuc, false), ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    public async Task<(int Queued, int Skipped)> RetryAllFailedPhotosAsync(int studioId, int albumId, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAsync($"photographer:album:{albumId}", ct);
        var album = await OwnedAsync(studioId, albumId, ct); RequireActive(album);
        var plan = await ActivePlanAsync(studioId, ct) ?? throw new PhotographerException("Cần gói dịch vụ còn hiệu lực để xử lý lại ảnh.");
        if (await db.CongViecNens.AnyAsync(x => x.AlbumId == albumId && x.HinhAnhId == null &&
            (x.TrangThai == TrangThaiCongViec.ChoXuLy || x.TrangThai == TrangThaiCongViec.DangChay), ct))
            throw new PhotographerException("Album đang có tác vụ xử lý toàn bộ. Vui lòng đợi tác vụ hiện tại hoàn thành.");

        var photos = await db.HinhAnhs.AsNoTracking().Where(x => x.AlbumId == albumId &&
            (x.TrangThaiNhapAnh == TrangThaiXuLy.ThatBai || x.TrangThaiNhanDien == TrangThaiXuLy.ThatBai))
            .Select(x => new { x.Id, x.TrangThaiNhapAnh }).ToListAsync(ct);
        var ids = photos.Select(x => x.Id).ToArray();
        var jobs = await db.CongViecNens.Where(x => x.AlbumId == albumId && x.HinhAnhId != null && ids.Contains(x.HinhAnhId.Value))
            .OrderByDescending(x => x.Id).ToListAsync(ct);
        var busy = jobs.Where(x => x.TrangThai is TrangThaiCongViec.ChoXuLy or TrangThaiCongViec.DangChay).Select(x => x.HinhAnhId!.Value).ToHashSet();
        var latest = jobs.GroupBy(x => (x.HinhAnhId!.Value, x.LoaiCongViec)).ToDictionary(g => g.Key, g => g.First());
        var queued = new List<int>();
        foreach (var photo in photos)
        {
            if (busy.Contains(photo.Id)) continue;
            var type = photo.TrangThaiNhapAnh == TrangThaiXuLy.ThatBai ? LoaiCongViec.NhapAnhTuDrive : LoaiCongViec.XuLyKhuonMat;
            if (type == LoaiCongViec.XuLyKhuonMat && (photo.TrangThaiNhapAnh != TrangThaiXuLy.HoanThanh || !plan.GoiDichVu.ChoPhepTimKhuonMat)) continue;
            latest.TryGetValue((photo.Id, type), out var job);
            if (job != null && job.SoLanThu >= job.SoLanThuToiDa) continue;
            if (job == null) db.CongViecNens.Add(new CongViecNen { AlbumId = albumId, HinhAnhId = photo.Id, LoaiCongViec = type });
            else ResetJob(job);
            queued.Add(photo.Id);
        }
        if (queued.Count > 0)
            await db.KhuonMatAnhs.Where(x => queued.Contains(x.HinhAnhId)).ExecuteUpdateAsync(s => s.SetProperty(x => x.ConHieuLuc, false), ct);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
        return (queued.Count, photos.Count - queued.Count);
    }

    public async Task RetryJobAsync(int studioId, long id, CancellationToken ct)
    {
        var albumId = await db.CongViecNens.Where(x => x.Id == id && x.Album.StudioId == studioId).Select(x => (int?)x.AlbumId).SingleOrDefaultAsync(ct)
            ?? throw new PhotographerException("Không tìm thấy tác vụ của studio.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await LockAsync($"photographer:album:{albumId}", ct);
        var album = await OwnedAsync(studioId, albumId, ct);
        var job = await db.CongViecNens.SingleAsync(x => x.Id == id && x.AlbumId == albumId, ct);
        if (job.TrangThai != TrangThaiCongViec.ThatBai || job.SoLanThu >= job.SoLanThuToiDa)
            throw new PhotographerException("Chỉ thử lại tác vụ thất bại còn số lần thử. Liên hệ quản trị viên nếu đã hết số lần.");
        if (job.LoaiCongViec == LoaiCongViec.DonDepAlbum)
        {
            if (album.TrangThai != TrangThaiAlbum.DangXoa && album.TrangThai != TrangThaiAlbum.HetHan && album.NgayHetHan > DateTime.UtcNow)
                throw new PhotographerException("Album chưa ở trạng thái cần dọn dữ liệu.");
        }
        else
        {
            RequireActive(album);
            if (await ActivePlanAsync(studioId, ct) == null) throw new PhotographerException("Cần gói dịch vụ còn hiệu lực để xử lý lại tác vụ.");
        }
        if (await db.CongViecNens.AnyAsync(x => x.AlbumId == albumId && (x.TrangThai == TrangThaiCongViec.ChoXuLy || x.TrangThai == TrangThaiCongViec.DangChay), ct))
            throw new PhotographerException("Album đang có tác vụ chờ hoặc đang chạy.");
        ResetJob(job);
        await db.SaveChangesAsync(ct); await tx.CommitAsync(ct);
    }
    private static void ResetJob(CongViecNen job)
    {
        job.TrangThai = TrangThaiCongViec.ChoXuLy; job.LanThuTiepTheo = DateTime.UtcNow;
        job.MaWorker = null; job.ThoiDiemHetHanKhoa = null; job.NgayBatDau = null; job.NgayHoanThanh = null;
        job.MaLoi = null; job.NoiDungLoi = null; job.TienDo = 0;
        // Attempt count is not reset: the worker increments it when claiming this same job.
    }
}


