using EventPhotoFinder.Areas.Admin.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "ChiQuanTriVien")]
public class AlbumController : Controller
{
    private readonly UngDungDbContext _db;
    public AlbumController(UngDungDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index(int? studioId, TrangThaiAlbum? trangThai, string? timKiem,
        int trang = 1, CancellationToken ct = default)
    {
        trang = Math.Max(1, trang);
        var q = _db.Albums.AsNoTracking().AsQueryable();
        if (studioId.HasValue) q = q.Where(x => x.StudioId == studioId);
        if (trangThai.HasValue) q = q.Where(x => x.TrangThai == trangThai);
        if (!string.IsNullOrWhiteSpace(timKiem)) q = q.Where(x => x.TenAlbum.Contains(timKiem.Trim()));
        ViewBag.Tong = await q.CountAsync(ct);
        ViewBag.Trang = trang;
        return View(await q.OrderByDescending(x => x.NgayTao).Skip((trang - 1) * 20).Take(20)
            .Select(x => new AlbumTomTat { Id = x.Id, TenAlbum = x.TenAlbum, StudioId = x.StudioId, TenStudio = x.Studio.TenStudio,
                TrangThai = x.TrangThai, NgayHetHan = x.NgayHetHan, SoAnh = x.DanhSachAnh.Count })
            .ToListAsync(ct));
    }

    [HttpGet]
    public async Task<IActionResult> ChiTiet(int id, CancellationToken ct)
    {
        var item = await _db.Albums.AsNoTracking().Include(x => x.Studio)
            .Include(x => x.DanhSachAnh).Include(x => x.DanhSachCongViec)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        return item == null ? NotFound() : View(item);
    }

    // Vô hiệu hóa album: chặn truy cập, không xóa ảnh nguồn trên Drive.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VoHieuHoa(int id, CancellationToken ct)
    {
        var album = await _db.Albums.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (album == null) return NotFound();
        if (album.TrangThai == TrangThaiAlbum.DangXoa) return BadRequest("Album đang dọn dữ liệu.");
        album.TrangThai = TrangThaiAlbum.HetHan;
        album.NgayHetHan = DateTime.UtcNow;
        album.NgayCapNhat = DateTime.UtcNow;
        // Ngừng các job chưa chạy; worker đang chạy vẫn phải kiểm tra trạng thái album.
        var pending = await _db.CongViecNens.Where(x => x.AlbumId == id && x.TrangThai == TrangThaiCongViec.ChoXuLy).ToListAsync(ct);
        foreach (var job in pending) job.TrangThai = TrangThaiCongViec.DaHuy;
        await _db.SaveChangesAsync(ct);
        TempData["ThongBao"] = "Đã vô hiệu hóa album. Cần có dịch vụ dọn dữ liệu khi hết hạn.";
        return RedirectToAction(nameof(ChiTiet), new { id });
    }
}
