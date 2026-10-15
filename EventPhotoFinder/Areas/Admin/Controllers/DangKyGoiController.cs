using EventPhotoFinder.Areas.Admin.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace EventPhotoFinder.Areas.Admin.Controllers;

public class DangKyGoiForm
{
    [Range(1, int.MaxValue)] public int StudioId { get; set; }
    [Range(1, int.MaxValue)] public int GoiDichVuId { get; set; }
    [Required] public DateTime NgayBatDau { get; set; } = DateTime.UtcNow;
    public DateTime? NgayHetHan { get; set; }
}

[Area("Admin")]
[Authorize(Policy = "ChiQuanTriVien")]
public class DangKyGoiController : Controller
{
    private readonly UngDungDbContext _db;
    public DangKyGoiController(UngDungDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index(int? studioId, CancellationToken ct)
    {
        var q = _db.DangKyGois.AsNoTracking().Include(x => x.Studio).Include(x => x.GoiDichVu).AsQueryable();
        if (studioId.HasValue) q = q.Where(x => x.StudioId == studioId.Value);
        return View(await q.OrderByDescending(x => x.NgayTao).Take(200).ToListAsync(ct));
    }

    [HttpGet]
    public async Task<IActionResult> GanGoi(int? studioId, CancellationToken ct)
    {
        ViewBag.Studios = await _db.Studios.AsNoTracking().Select(x => new LuaChonVm { Id = x.Id, Ten = x.TenStudio }).ToListAsync(ct);
        ViewBag.GoiDichVus = await _db.GoiDichVus.AsNoTracking().Where(x => x.DangHoatDong)
            .Select(x => new LuaChonVm { Id = x.Id, Ten = x.TenGoi }).ToListAsync(ct);
        return View(new DangKyGoiForm { StudioId = studioId ?? 0 });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GanGoi(DangKyGoiForm form, CancellationToken ct)
    {
        if (form.NgayBatDau.Kind != DateTimeKind.Utc || form.NgayHetHan?.Kind != DateTimeKind.Utc)
        {
            // Form HTML không truyền DateTimeKind; quy ước người nhập dùng UTC.
            form.NgayBatDau = DateTime.SpecifyKind(form.NgayBatDau, DateTimeKind.Utc);
            if(form.NgayHetHan.HasValue)form.NgayHetHan=DateTime.SpecifyKind(form.NgayHetHan.Value,DateTimeKind.Utc);
        }
        await using var tx=await _db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable,ct);
        await EventPhotoFinder.Services.Photographer.PlanSnapshot.LockStudioAsync(_db,form.StudioId,ct);
        var plan=await _db.GoiDichVus.AsNoTracking().SingleOrDefaultAsync(x=>x.Id==form.GoiDichVuId && x.DangHoatDong,ct);
        if(plan!=null && form.NgayBatDau.Year<=9980){
            var maximum=form.NgayBatDau.AddDays(plan.SoNgayHieuLuc);
            form.NgayHetHan??=maximum;
            if(form.NgayHetHan>maximum)ModelState.AddModelError(nameof(form.NgayHetHan),"Thời gian cấp vượt số ngày hiệu lực của gói.");
        }else if(form.NgayBatDau.Year>9980)ModelState.AddModelError(nameof(form.NgayBatDau),"Ngày bắt đầu không hợp lệ.");
        if (form.NgayHetHan <= form.NgayBatDau) ModelState.AddModelError(nameof(form.NgayHetHan), "Ngày hết hạn phải sau ngày bắt đầu.");
        if (!await _db.Studios.AnyAsync(x => x.Id == form.StudioId && x.NguoiDung.DangHoatDong, ct))
            ModelState.AddModelError(nameof(form.StudioId), "Studio không tồn tại hoặc đã bị khóa.");
        if (!await _db.GoiDichVus.AnyAsync(x => x.Id == form.GoiDichVuId && x.DangHoatDong, ct))
            ModelState.AddModelError(nameof(form.GoiDichVuId), "Gói dịch vụ không hợp lệ.");
        if (!ModelState.IsValid)
        {
            ViewBag.Studios = await _db.Studios.AsNoTracking().Select(x => new LuaChonVm { Id = x.Id, Ten = x.TenStudio }).ToListAsync(ct);
            ViewBag.GoiDichVus = await _db.GoiDichVus.AsNoTracking().Where(x => x.DangHoatDong)
                .Select(x => new LuaChonVm { Id = x.Id, Ten = x.TenGoi }).ToListAsync(ct);
            return View(form);
        }
        // Chỉ cho phép một gói đang có hiệu lực tại cùng thời điểm.
        var overlap = await _db.DangKyGois.AnyAsync(x => x.StudioId == form.StudioId &&
            x.TrangThai == TrangThaiDangKyGoi.HoatDong &&
            x.NgayBatDau < form.NgayHetHan && x.NgayHetHan > form.NgayBatDau, ct);
        if (overlap)
        {
            ModelState.AddModelError("", "Studio đã có gói hoạt động trùng khoảng thời gian.");
            ViewBag.Studios = await _db.Studios.AsNoTracking().Select(x => new LuaChonVm { Id = x.Id, Ten = x.TenStudio }).ToListAsync(ct);
            ViewBag.GoiDichVus = await _db.GoiDichVus.AsNoTracking().Where(x => x.DangHoatDong)
                .Select(x => new LuaChonVm { Id = x.Id, Ten = x.TenGoi }).ToListAsync(ct);
            return View(form);
        }
        _db.DangKyGois.Add(new DangKyGoi
        {
            StudioId = form.StudioId, GoiDichVuId = form.GoiDichVuId,
            NgayBatDau = form.NgayBatDau, NgayHetHan = form.NgayHetHan!.Value,
            CauHinhGoi=EventPhotoFinder.Services.Photographer.PlanSnapshot.Capture(plan!),
            TrangThai = TrangThaiDangKyGoi.HoatDong
        });
        await _db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        TempData["ThongBao"] = "Đã gán gói dịch vụ.";
        return RedirectToAction(nameof(Index), new { studioId = form.StudioId });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> HuyGoi(int id, CancellationToken ct)
    {
        var item = await _db.DangKyGois.FindAsync(new object[] { id }, ct);
        if (item == null) return NotFound();
        item.TrangThai = TrangThaiDangKyGoi.DaHuy;
        await _db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Index), new { studioId = item.StudioId });
    }
}
