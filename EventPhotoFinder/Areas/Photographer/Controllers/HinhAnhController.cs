using EventPhotoFinder.Services.Downloads;
using EventPhotoFinder.Services.GoogleDrive;
using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace EventPhotoFinder.Areas.Photographer.Controllers;
public class HinhAnhController(UngDungDbContext db, PhotographerAlbumService albums, PrivatePhotoStorage storage, DisplayPhotoService display) : CoSoThoAnhController(db)
{
    [HttpGet] public async Task<IActionResult> Index(int albumId, bool chiLoi = false, string? timKiem = null, int trang = 1, CancellationToken ct = default)
    {
        var album = await LayAlbumAsync(albumId, ct); if (album == null) return NotFound();
        var query = Db.HinhAnhs.AsNoTracking().Where(x => x.AlbumId == albumId);
        if (chiLoi) query = query.Where(x => x.TrangThaiNhapAnh == TrangThaiXuLy.ThatBai || x.TrangThaiNhanDien == TrangThaiXuLy.ThatBai);
        timKiem = timKiem?.Trim();
        if (!string.IsNullOrEmpty(timKiem)) query = query.Where(x => x.TenTepGoc.Contains(timKiem));
        var model = new HinhAnhDanhSachVM { Album = album, ChiLoi = chiLoi, TimKiem = timKiem, KichThuoc = 24, Tong = await query.CountAsync(ct) };
        model.Trang = Math.Clamp(trang, 1, model.SoTrang);
        model.Anh = await query.OrderBy(x => x.Id).Skip((model.Trang - 1) * model.KichThuoc).Take(model.KichThuoc).ToListAsync(ct);
        return View(model);
    }
    [HttpGet] public async Task<IActionResult> Xem(int id, bool nho = false, CancellationToken ct = default)
    {
        var photo = await Db.HinhAnhs.AsNoTracking().Include(x => x.Album).SingleOrDefaultAsync(x => x.Id == id && x.Album.StudioId == StudioId, ct);
        if (photo == null || !PhotographerUi.ConHieuLuc(photo.Album)) return NotFound();
        string? relative;
        try { relative = await display.GetRelativeAsync(photo, nho, ct); }
        catch (DriveException ex) { return Problem(title: ex.Message, statusCode: 502); }
        var url=await storage.GetRemoteUrlAsync(relative,null,ct);
        var path = url == null ? await storage.GetLocalPathAsync(relative,ct) : null;
        if(!await Db.Albums.AsNoTracking().AnyAsync(x=>x.Id==photo.AlbumId && x.StudioId==StudioId && x.NgayHetHan>DateTime.UtcNow && x.TrangThai!=TrangThaiAlbum.DangXoa && x.TrangThai!=TrangThaiAlbum.HetHan,ct))return NotFound();
        if(url!=null)return Redirect(url);
        if (path == null || !System.IO.File.Exists(path)) return NotFound();
        var mime = Path.GetExtension(path).ToLowerInvariant() switch { ".png" => "image/png", ".jpg" or ".jpeg" => "image/jpeg", ".webp" => "image/webp", _ => null };
        return mime == null ? NotFound() : PhysicalFile(path, mime);
    }
    [HttpGet] public async Task<IActionResult> Goc(int id, [FromServices] DriveOriginalService originals, CancellationToken ct, bool taiVe = false)
    {
        var photo = await Db.HinhAnhs.AsNoTracking().Include(x => x.Album)
            .SingleOrDefaultAsync(x => x.Id == id && x.Album.StudioId == StudioId, ct);
        if (photo == null || !PhotographerUi.ConHieuLuc(photo.Album)) return NotFound();
        string path;
        var signed=await originals.GetRemoteUrlAsync(photo,taiVe?photo.TenTepGoc:null,ct);
        if(signed!=null){
            if(!await Db.Albums.AsNoTracking().AnyAsync(x=>x.Id==photo.AlbumId && x.StudioId==StudioId && x.NgayHetHan>DateTime.UtcNow && x.TrangThai!=TrangThaiAlbum.DangXoa && x.TrangThai!=TrangThaiAlbum.HetHan,ct))return NotFound();
            return Redirect(signed);
        }
        try { path = await originals.GetPathAsync(photo, ct); }
        catch (DriveException ex) { return Problem(title: ex.Message, statusCode: 502); }
        // Album may be deleted or expire while downloading a large original.
        if (!await Db.Albums.AsNoTracking().AnyAsync(x => x.Id == photo.AlbumId && x.StudioId == StudioId && x.NgayHetHan > DateTime.UtcNow && x.TrangThai != TrangThaiAlbum.DangXoa && x.TrangThai != TrangThaiAlbum.HetHan, ct)) return NotFound();
        var result = PhysicalFile(path, Path.GetExtension(path).Equals(".png", StringComparison.OrdinalIgnoreCase) ? "image/png" : "image/jpeg");
        if (taiVe) result.FileDownloadName = Path.GetFileName(photo.TenTepGoc.Replace((char)92, (char)47));
        return result;
    }
    [HttpPost,RequestSizeLimit(64*1024)]
    public async Task<IActionResult> TaiNhieu(int albumId,int[]? hinhAnhIds,[FromServices] DriveOriginalService originals,CancellationToken ct)
    {
        var album=await LayAlbumAsync(albumId,ct);if(album==null || !PhotographerUi.ConHieuLuc(album))return NotFound();
        var ids=(hinhAnhIds ?? Array.Empty<int>()).Distinct().ToArray();
        if(ids.Length==0 || ids.Length>25)return BadRequest("Chọn từ 1 đến 25 ảnh để tải ZIP.");
        var photos=await Db.HinhAnhs.AsNoTracking().Where(x=>x.AlbumId==albumId && x.Album.StudioId==StudioId && ids.Contains(x.Id) && x.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh).OrderBy(x=>x.Id).ToListAsync(ct);
        if(photos.Count!=ids.Length)return NotFound();
        if(photos.Sum(x=>x.KichThuocTep)>500L*1024*1024)return BadRequest("Tổng dung lượng ảnh đã chọn vượt 500 MB. Chọn ít ảnh hơn hoặc tải riêng.");
        return new SelectedPhotoZipResult(photos,albumId,StudioId,Db,originals);
    }
    [HttpPost] public async Task<IActionResult> ThuLai(int id, CancellationToken ct)
    {
        var photo = await Db.HinhAnhs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.Album.StudioId == StudioId, ct);
        if (photo == null) return NotFound();
        return await ThaoTacAsync(() => albums.RetryPhotoAsync(StudioId, id, ct), "Đã xếp hàng xử lý lại ảnh.", nameof(Index), "HinhAnh", new { albumId = photo.AlbumId, chiLoi = true });
    }
    [HttpPost] public async Task<IActionResult> ThuLaiTatCa(int albumId, CancellationToken ct)
    {
        var album = await LayAlbumAsync(albumId, ct); if (album == null) return NotFound();
        try {
            var result = await albums.RetryAllFailedPhotosAsync(StudioId, albumId, ct);
            TempData["ThanhCong"] = result.Queued == 0 && result.Skipped == 0 ? "Album không có ảnh lỗi cần xử lý lại." : result.Queued == 0
                ? $"Không có ảnh lỗi đủ điều kiện xếp hàng. {result.Skipped} ảnh đang có tác vụ, hết lượt thử hoặc chưa đủ điều kiện nhận diện."
                : $"Đã xếp hàng xử lý lại {result.Queued} ảnh lỗi trong toàn bộ album. Bỏ qua {result.Skipped} ảnh đang có tác vụ, hết lượt thử hoặc chưa đủ điều kiện nhận diện.";
        }
        catch (PhotographerException ex) { TempData["Loi"] = ex.Message; }
        return RedirectToAction("ChiTiet", "Album", new { id = albumId });
    }
}






