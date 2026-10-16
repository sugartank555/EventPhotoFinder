using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Options;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using QRCoder;
using EventPhotoFinder.Services.GoogleDrive;

namespace EventPhotoFinder.Areas.Photographer.Controllers;
public class AlbumController(UngDungDbContext db, PhotographerAlbumService albums, ShareLinkService links, IOptions<PhotographerOptions> options, IGoogleDriveClient drive) : CoSoThoAnhController(db)
{
    [HttpGet] public async Task<IActionResult> Index(string? timKiem, TrangThaiAlbum? trangThai, int trang = 1, CancellationToken ct = default,string? thoiHan=null)
    {
        var query = Db.Albums.AsNoTracking().Where(x => x.StudioId == StudioId && x.TrangThai != TrangThaiAlbum.DangXoa);
        timKiem = timKiem?.Trim();
        if (!string.IsNullOrEmpty(timKiem)) query = query.Where(x => x.TenAlbum.Contains(timKiem));
        if (trangThai.HasValue) query = query.Where(x => x.TrangThai == trangThai.Value);
        var now=DateTime.UtcNow;var soon=now.AddDays(7);
        if(thoiHan=="sap-het-han")query=query.Where(x=>x.NgayHetHan>now && x.NgayHetHan<=soon && x.TrangThai!=TrangThaiAlbum.HetHan);
        else if(thoiHan=="het-han")query=query.Where(x=>x.NgayHetHan<=now || x.TrangThai==TrangThaiAlbum.HetHan);
        else thoiHan=null;
        var model = new AlbumDanhSachVM { Tong = await query.CountAsync(ct), TimKiem = timKiem, TrangThai = trangThai,ThoiHan=thoiHan };
        model.Trang = Math.Clamp(trang, 1, model.SoTrang);
        model.Albums = await query.OrderByDescending(x => x.NgayTao).ThenByDescending(x => x.Id).Skip((model.Trang - 1) * model.KichThuoc).Take(model.KichThuoc).ToListAsync(ct);
        return View(model);
    }
    [HttpGet] public async Task<IActionResult> TaoMoi(CancellationToken ct)
    {
        var form = new AlbumVM(); await albums.FillFormAsync(form, StudioId, DateTime.UtcNow, ct);
        if (form.NgayHetHanToiDa < form.NgayHetHan) form.NgayHetHan = form.NgayHetHanToiDa.Value;
        if (form.Goi != null && !form.Goi.GoiDichVu.ChoPhepTimKhuonMat) form.ChoPhepXemTatCaAnh = true;
        return View(form);
    }
    [HttpPost] public async Task<IActionResult> TaoMoi(AlbumVM form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            var check = await DriveFolderCheck.CheckAsync(drive, form.LinkThuMucDrive, ct);
            if (check.Status != "public") ModelState.AddModelError(nameof(form.LinkThuMucDrive), check.Message);
            else
            {
                try { form.VerifiedDriveFolders = await DriveFolderSelection.ResolveAsync(drive, form.LinkThuMucDrive, form.IncludeDriveRoot, form.SelectedDriveFolderIds, ct, form.SelectedDriveFolderPaths); }
                catch (PhotographerException ex) { ModelState.AddModelError(nameof(form.SelectedDriveFolderIds), ex.Message); }
                catch (DriveException) { ModelState.AddModelError(nameof(form.SelectedDriveFolderIds), "Chưa xác minh được thư mục đã chọn. Kiểm tra quyền chia sẻ và thử lại."); }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested) { ModelState.AddModelError(nameof(form.SelectedDriveFolderIds), "Google Drive phản hồi quá lâu. Vui lòng thử lại."); }
            }
        }
        if (ModelState.IsValid)
        {
            try { var id = await albums.CreateAsync(StudioId, form, ct); TempData["ThanhCong"] = "Đã lưu album. Ảnh từ Drive sẽ tự hiện dần tại đây."; return RedirectToAction(nameof(ChiTiet), new { id }); }
            catch (PhotographerException ex) { ModelState.AddModelError("", ex.Message); }
        }
        await albums.FillFormAsync(form, StudioId, DateTime.UtcNow, ct); return View(form);
    }
    [HttpGet] public async Task<IActionResult> ChiTiet(int id, CancellationToken ct)
    {
        var album = await LayAlbumAsync(id, ct); if (album == null) return NotFound();
        var photos = Db.HinhAnhs.AsNoTracking().Where(x => x.AlbumId == id);
        return View(new AlbumChiTietVM {
            Album = album, TongAnh = await photos.CountAsync(ct),
            AnhHoanThanh = await photos.CountAsync(x => x.TrangThaiNhanDien == TrangThaiXuLy.HoanThanh, ct),
            AnhLoi = await photos.CountAsync(x => x.TrangThaiNhapAnh == TrangThaiXuLy.ThatBai || x.TrangThaiNhanDien == TrangThaiXuLy.ThatBai, ct),
            Anh = await photos.OrderBy(x => x.Id).Take(48).ToListAsync(ct),
            Jobs = await Db.CongViecNens.AsNoTracking().Where(x => x.AlbumId == id)
                .OrderByDescending(x => x.TrangThai == TrangThaiCongViec.DangChay)
                .ThenByDescending(x => x.TrangThai == TrangThaiCongViec.ChoXuLy)
                .ThenByDescending(x => x.Id).Take(1).ToListAsync(ct)
        });
    }
    [HttpGet] public async Task<IActionResult> TienDo(int id, CancellationToken ct)
    {
        var album = await LayAlbumAsync(id, ct); if (album == null) return NotFound();
        var photos = Db.HinhAnhs.Where(x => x.AlbumId == id);
        var jobs = await Db.CongViecNens.AsNoTracking().Where(x => x.AlbumId == id)
                .OrderByDescending(x => x.TrangThai == TrangThaiCongViec.DangChay)
                .ThenByDescending(x => x.TrangThai == TrangThaiCongViec.ChoXuLy)
                .ThenByDescending(x => x.Id).Take(1)
            .Select(x => new { x.Id, x.TrangThai, x.TienDo, x.LoaiCongViec, x.NoiDungLoi }).ToListAsync(ct);
        var gallery = await photos.AsNoTracking().OrderBy(x => x.Id).Take(48)
            .Select(x => new { x.Id, x.TenTepGoc, x.TrangThaiNhapAnh, x.DuongDanAnhNho, x.ChieuRong, x.ChieuCao }).ToListAsync(ct);
        var counts = await photos.GroupBy(x => x.AlbumId).Select(g => new {
            total=g.Count(), faces=g.Count(x=>x.TrangThaiNhanDien==TrangThaiXuLy.HoanThanh),
            errors=g.Count(x=>x.TrangThaiNhapAnh==TrangThaiXuLy.ThatBai || x.TrangThaiNhanDien==TrangThaiXuLy.ThatBai),
            imported=g.Count(x=>x.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh), failed=g.Count(x=>x.TrangThaiNhapAnh==TrangThaiXuLy.ThatBai),
            pending=g.Count(x=>x.TrangThaiNhapAnh==TrangThaiXuLy.ChoXuLy || x.TrangThaiNhapAnh==TrangThaiXuLy.DangXuLy)
        }).SingleOrDefaultAsync(ct);
        return Json(new {
            anh = gallery.Select(x => new { id = x.Id, ten = x.TenTepGoc, width=x.ChieuRong, height=x.ChieuCao,
                url = PhotographerUi.ConHieuLuc(album) && x.DuongDanAnhNho != null
                    ? Url.Action("Xem", "HinhAnh", new { id = x.Id, nho = true, v = PhotographerUi.PhotoRevision(x.DuongDanAnhNho) }) : null,
                xemUrl = PhotographerUi.ConHieuLuc(album) && x.DuongDanAnhNho != null ? Url.Action("Xem", "HinhAnh", new { id = x.Id, v = PhotographerUi.PhotoRevision(x.DuongDanAnhNho) }) : null,
                gocUrl = PhotographerUi.ConHieuLuc(album) ? Url.Action("Goc", "HinhAnh", new { id = x.Id, v = PhotographerUi.PhotoRevision(x.DuongDanAnhNho) }) : null,
                chonBia = x.TrangThaiNhapAnh == TrangThaiXuLy.HoanThanh,
                gocSanSang = x.TrangThaiNhapAnh == TrangThaiXuLy.HoanThanh,
                trangThai = PhotographerUi.Ten(x.TrangThaiNhapAnh) }),
            thongBao = jobs.FirstOrDefault(x=>!string.IsNullOrWhiteSpace(x.NoiDungLoi))?.NoiDungLoi,
            trangThai = PhotographerUi.Ten(album.TrangThai), mau = PhotographerUi.Mau(album.TrangThai),
            nhapThanhCong = counts?.imported ?? 0,
            nhapLoi = counts?.failed ?? 0,
            nhapCho = counts?.pending ?? 0,
            tongAnh = counts?.total ?? 0,
            hoanThanh = counts?.faces ?? 0,
            loi = counts?.errors ?? 0,
            dangXuLy = jobs.Any(x => x.TrangThai is TrangThaiCongViec.ChoXuLy or TrangThaiCongViec.DangChay),
            jobs = jobs.Select(x => new { id = x.Id, ten = PhotographerUi.Ten(x.LoaiCongViec), trangThai = PhotographerUi.Ten(x.TrangThai), tienDo = Math.Clamp(x.TienDo, 0, 100), loi=x.NoiDungLoi })
        });
    }
    [HttpGet] public async Task<IActionResult> ChinhSua(int id, CancellationToken ct)
    {
        var album = await LayAlbumAsync(id, ct); if (album == null) return NotFound();
        if (!PhotographerUi.ConHieuLuc(album)) { TempData["Loi"] = "Album đã hết hạn hoặc đang xóa."; return RedirectToAction(nameof(ChiTiet), new { id }); }
        var form = new AlbumVM { TenAlbum = album.TenAlbum, MoTa = album.MoTa, NgayDienRa = album.NgayDienRa.AddHours(7).Date, NgayHetHan = album.NgayHetHan.AddHours(7).Date, LinkThuMucDrive = album.LinkThuMucDrive, ChoPhepTaiAnh = album.ChoPhepTaiAnh, ChoPhepXemTatCaAnh = album.ChoPhepXemTatCaAnh, CoMatKhau = album.MatKhauAlbumMaHoa != null };
        await albums.FillFormAsync(form, StudioId, album.NgayTao, ct); return View(form);
    }
    [HttpPost] public async Task<IActionResult> ChinhSua(int id, AlbumVM form, CancellationToken ct)
    {
        var album = await LayAlbumAsync(id, ct); if (album == null) return NotFound();
        ModelState.Remove(nameof(form.LinkThuMucDrive)); form.LinkThuMucDrive = album.LinkThuMucDrive; form.CoMatKhau = album.MatKhauAlbumMaHoa != null;
        if (ModelState.IsValid)
        {
            try { await albums.EditAsync(StudioId, id, form, ct); TempData["ThanhCong"] = "Đã cập nhật thông tin và cài đặt album."; return RedirectToAction(nameof(ChiTiet), new { id }); }
            catch (PhotographerException ex) { ModelState.AddModelError("", ex.Message); }
        }
        await albums.FillFormAsync(form, StudioId, album.NgayTao, ct); return View(form);
    }
    [HttpGet] public async Task<IActionResult> ChiaSe(int id, CancellationToken ct)
    {
        var album = await LayAlbumAsync(id, ct); if (album == null) return NotFound();
        return View(new ChiaSeVM { Album = album, Link = PhotographerUi.ConHieuLuc(album) ? links.GetLink(album) : null, VisitorDaCauHinh = options.Value.VisitorEnabled, DuoiLink = album.DuoiLinkChiaSe });
    }
    [HttpPost] public async Task<IActionResult> LuuDuoiLink(int id, string? duoiLink, CancellationToken ct)
    {
        var album = await LayAlbumAsync(id, ct); if (album == null) return NotFound();
        try
        {
            await albums.SetShareSlugAsync(StudioId, id, duoiLink, ct);
            TempData["ThanhCong"] = "Đã lưu đuôi link chia sẻ. Link và mã QR đã được cập nhật.";
            return RedirectToAction(nameof(ChiaSe), new { id });
        }
        catch (PhotographerException ex)
        {
            ModelState.AddModelError(nameof(ChiaSeVM.DuoiLink), ex.Message);
            return View("ChiaSe", new ChiaSeVM { Album = album, Link = PhotographerUi.ConHieuLuc(album) ? links.GetLink(album) : null, VisitorDaCauHinh = options.Value.VisitorEnabled, DuoiLink = duoiLink });
        }
    }
    [HttpGet] public async Task<IActionResult> MaQr(int id, bool taiVe = false, CancellationToken ct = default)
    {
        var album = await LayAlbumAsync(id, ct); if (album == null || !PhotographerUi.ConHieuLuc(album)) return NotFound();
        var link = links.GetLink(album); if (link == null) return NotFound();
        using var data = QRCodeGenerator.GenerateQrCode(link, QRCodeGenerator.ECCLevel.Q);
        using var qr = new PngByteQRCode(data);
        var bytes = qr.GetGraphic(8);
        return taiVe ? File(bytes, "image/png", $"album-{id}-qr.png") : File(bytes, "image/png");
    }
    [HttpPost] public async Task<IActionResult> DongBo(int id, CancellationToken ct)
    {
        if (await LayAlbumAsync(id, ct) == null) return NotFound();
        return await ThaoTacAsync(() => albums.QueueSyncAsync(StudioId, id, ct), "Đã xếp hàng đồng bộ ảnh từ Drive.", nameof(ChiTiet), "Album", new { id });
    }
    [HttpPost] public async Task<IActionResult> DoiLink(int id, CancellationToken ct)
    {
        if (await LayAlbumAsync(id, ct) == null) return NotFound();
        return await ThaoTacAsync(() => albums.RotateAsync(StudioId, id, ct), "Đã thu hồi link cũ và tạo link mới. Mã QR cũ cũng không còn hiệu lực.", nameof(ChiaSe), "Album", new { id });
    }
    [HttpPost] public async Task<IActionResult> ChonAnhBia(int id, int hinhAnhId, CancellationToken ct)
    {
        if (await LayAlbumAsync(id, ct) == null) return NotFound();
        return await ThaoTacAsync(() => albums.SetCoverAsync(StudioId, id, hinhAnhId, ct), "Đã cập nhật ảnh bìa.", nameof(ChiTiet), "Album", new { id });
    }
    [HttpGet] public async Task<IActionResult> Xoa(int id, CancellationToken ct)
    {
        var album = await LayAlbumAsync(id, ct); return album == null ? NotFound() : View(album);
    }
    [HttpPost, ActionName("Xoa")] public async Task<IActionResult> XacNhanXoa(int id, CancellationToken ct)
    {
        if (await LayAlbumAsync(id, ct) == null) return NotFound();
        return await ThaoTacAsync(() => albums.DeleteAsync(StudioId, id, ct), "Đã ngừng chia sẻ album và xếp hàng dọn dữ liệu. Ảnh gốc trên Google Drive được giữ nguyên.", nameof(Index), "Album");
    }
}




