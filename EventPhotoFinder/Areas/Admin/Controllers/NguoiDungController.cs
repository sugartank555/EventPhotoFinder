using EventPhotoFinder.Areas.Admin.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace EventPhotoFinder.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "ChiQuanTriVien")]
public class NguoiDungController : Controller
{
    private readonly UngDungDbContext _db;
    public NguoiDungController(UngDungDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index(string? timKiem, bool? dangHoatDong, int trang = 1, CancellationToken ct = default)
    {
        trang = Math.Max(1, trang);
        var q = _db.NguoiDungs.AsNoTracking().Where(x => x.VaiTro == VaiTroNguoiDung.ThoAnh);
        if (!string.IsNullOrWhiteSpace(timKiem))
        {
            var key = timKiem.Trim();
            q = q.Where(x => x.Email.Contains(key) || x.HoTen.Contains(key));
        }
        if (dangHoatDong.HasValue) q = q.Where(x => x.DangHoatDong == dangHoatDong.Value);
        ViewBag.Tong = await q.CountAsync(ct);
        ViewBag.Trang = trang;
        ViewBag.TimKiem = timKiem;
        var users = await q.OrderByDescending(x => x.NgayTao).Skip((trang - 1) * 20).Take(20)
            .Select(x => new NguoiDungTomTat { Id = x.Id, HoTen = x.HoTen, Email = x.Email, DangHoatDong = x.DangHoatDong, NgayTao = x.NgayTao, TenStudio = x.Studio == null ? null : x.Studio.TenStudio })
            .ToListAsync(ct);
        return View(users);
    }

    [HttpGet]
    public async Task<IActionResult> ChiTiet(int id, CancellationToken ct)
    {
        var user = await _db.NguoiDungs.AsNoTracking().Include(x => x.Studio)
            .FirstOrDefaultAsync(x => x.Id == id && x.VaiTro == VaiTroNguoiDung.ThoAnh, ct);
        return user == null ? NotFound() : View(user);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DoiTrangThai(int id, bool kichHoat, CancellationToken ct)
    {
        var user = await _db.NguoiDungs.FirstOrDefaultAsync(x => x.Id == id && x.VaiTro == VaiTroNguoiDung.ThoAnh, ct);
        if (user == null) return NotFound();
        user.DangHoatDong = kichHoat;
        user.PhienBanXacThuc++; // Cookie cũ bị từ chối khi cấu hình OnValidatePrincipal
        await _db.SaveChangesAsync(ct);
        TempData["ThongBao"] = kichHoat ? "Đã mở khóa tài khoản." : "Đã khóa tài khoản.";
        return RedirectToAction(nameof(ChiTiet), new { id });
    }
}
