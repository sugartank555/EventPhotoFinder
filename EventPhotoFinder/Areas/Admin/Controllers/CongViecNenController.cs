using EventPhotoFinder.Areas.Admin.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "ChiQuanTriVien")]
public class CongViecNenController : Controller
{
    private readonly UngDungDbContext _db;
    public CongViecNenController(UngDungDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index(TrangThaiCongViec? trangThai, int? albumId, int trang = 1, CancellationToken ct = default)
    {
        trang = Math.Max(1, trang);
        var q = _db.CongViecNens.AsNoTracking().AsQueryable();
        if (trangThai.HasValue) q = q.Where(x => x.TrangThai == trangThai);
        if (albumId.HasValue) q = q.Where(x => x.AlbumId == albumId);
        ViewBag.Tong = await q.CountAsync(ct);
        ViewBag.Trang = trang;
        return View(await q.OrderByDescending(x => x.NgayTao).Skip((trang - 1) * 30).Take(30)
            .Select(x => new CongViecTomTat { Id = x.Id, AlbumId = x.AlbumId, TenAlbum = x.Album.TenAlbum, HinhAnhId = x.HinhAnhId,
                LoaiCongViec = x.LoaiCongViec, TrangThai = x.TrangThai, SoLanThu = x.SoLanThu, SoLanThuToiDa = x.SoLanThuToiDa, TienDo = x.TienDo,
                MaLoi = x.MaLoi, NoiDungLoi = x.NoiDungLoi, NgayTao = x.NgayTao }).ToListAsync(ct));
    }

    [HttpGet]
    public async Task<IActionResult> ChiTiet(long id, CancellationToken ct)
    {
        var x = await _db.CongViecNens.AsNoTracking().Include(x => x.Album)
            .Include(x => x.HinhAnh).FirstOrDefaultAsync(x => x.Id == id, ct);
        return x == null ? NotFound() : View(x);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ThuLai(long id, CancellationToken ct)
    {
        var job = await _db.CongViecNens.Include(x => x.Album).FirstOrDefaultAsync(x => x.Id == id, ct);
        if (job == null) return NotFound();
        if (job.TrangThai != TrangThaiCongViec.ThatBai)
            return BadRequest("Chỉ được thử lại công việc thất bại.");
        if (job.Album.TrangThai is TrangThaiAlbum.HetHan or TrangThaiAlbum.DangXoa ||
            job.Album.NgayHetHan <= DateTime.UtcNow)
            return BadRequest("Album đã hết hạn hoặc đang xóa.");
        if (job.SoLanThu >= job.SoLanThuToiDa)
            return BadRequest("Job đã vượt số lần thử tối đa. Cần điều tra lỗi trước khi xử lý.");
        // Không tăng số lần thử tại đây; worker tăng khi thực sự claim job.
        job.TrangThai = TrangThaiCongViec.ChoXuLy;
        job.LanThuTiepTheo = DateTime.UtcNow;
        job.MaLoi = null;
        job.NoiDungLoi = null;
        job.MaWorker = null;
        job.ThoiDiemHetHanKhoa = null;
        await _db.SaveChangesAsync(ct);
        TempData["ThongBao"] = "Đã đưa job trở lại hàng đợi.";
        return RedirectToAction(nameof(ChiTiet), new { id });
    }
}
