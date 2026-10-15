using EventPhotoFinder.Areas.Admin.ViewModels;
using EventPhotoFinder.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "ChiQuanTriVien")]
public class StudioController : Controller
{
    private readonly UngDungDbContext _db;
    public StudioController(UngDungDbContext db) => _db = db;
    [HttpPost,ValidateAntiForgeryToken]
    public async Task<IActionResult> DoiSoatDungLuong(int id,[FromServices] EventPhotoFinder.Services.Photographer.PrivatePhotoStorage storage,[FromServices] EventPhotoFinder.Services.Photographer.StorageQuotaService quota,CancellationToken ct)
    {
        try{
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromMinutes(4));
            var bytes=await quota.ReconcileAsync(id,storage,deadline.Token);
            TempData["ThongBao"]=$"Đã đối soát dung lượng: {bytes:N0} byte. Không thay đổi hoặc xóa ảnh.";
        }catch(OperationCanceledException)when(!ct.IsCancellationRequested){TempData["ThongBao"]="Đối soát chưa hoàn tất trong thời gian cho phép. Dữ liệu dung lượng cũ được giữ lại.";}
        catch(Exception ex)when(ex is EventPhotoFinder.Services.Photographer.PhotographerException or IOException or NotSupportedException){TempData["ThongBao"]="Chưa đối soát được dung lượng. Kiểm tra kho lưu trữ và thử lại. "+(ex is EventPhotoFinder.Services.Photographer.PhotographerException?ex.Message:"");}
        return RedirectToAction(nameof(ChiTiet),new{id});
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? timKiem, int trang = 1, CancellationToken ct = default)
    {
        trang = Math.Max(1, trang);
        var q = _db.Studios.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(timKiem))
        {
            var key = timKiem.Trim();
            q = q.Where(x => x.TenStudio.Contains(key) || x.NguoiDung.Email.Contains(key));
        }
        ViewBag.Tong = await q.CountAsync(ct);
        ViewBag.Trang = trang;
        var items = await q.OrderByDescending(x => x.NgayTao).Skip((trang - 1) * 20).Take(20)
            .Select(x => new StudioTomTat { Id = x.Id, TenStudio = x.TenStudio, ThongTinLienHe = x.ThongTinLienHe, NguoiDungId = x.NguoiDungId, Email = x.NguoiDung.Email, KichHoat = x.NguoiDung.DangHoatDong, SoAlbum = x.DanhSachAlbum.Count })
            .ToListAsync(ct);
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> ChiTiet(int id, CancellationToken ct)
    {
        var studio = await _db.Studios.AsNoTracking().Include(x => x.NguoiDung)
            .Include(x => x.DanhSachDangKyGoi).ThenInclude(x => x.GoiDichVu)
            .Include(x => x.DanhSachAlbum)
            .FirstOrDefaultAsync(x => x.Id == id, ct);
        return studio == null ? NotFound() : View(studio);
    }
}
