using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using EventPhotoFinder.Models;
using EventPhotoFinder.ViewModels;
namespace EventPhotoFinder.Areas.Photographer.Controllers;
public class GoiDichVuController(UngDungDbContext db, PhotographerAlbumService albums, PlanRegistrationService registrations) : CoSoThoAnhController(db)
{
    [HttpGet]
    public async Task<IActionResult> DangKy(int goiDichVuId, CancellationToken ct)
    {
        var plan = await Db.GoiDichVus.AsNoTracking().SingleOrDefaultAsync(x => x.Id == goiDichVuId && x.DangHoatDong, ct);
        return plan == null ? NotFound() : View(new PlanRegistrationForm { GoiDichVuId = plan.Id, Goi = plan,
            DuKien = await registrations.PreviewAsync(StudioId, plan, CachApDungGoi.ThayNgay, ct) });
    }

    [HttpPost]
    public async Task<IActionResult> DangKy([Bind("GoiDichVuId,CachApDung,GhiChu,DongY")] PlanRegistrationForm form, CancellationToken ct)
    {
        form.Goi = await Db.GoiDichVus.AsNoTracking().SingleOrDefaultAsync(x => x.Id == form.GoiDichVuId && x.DangHoatDong, ct);
        if (form.Goi == null) return NotFound();
        form.DuKien = await registrations.PreviewAsync(StudioId, form.Goi, form.CachApDung, ct);
        if (!form.DongY) ModelState.AddModelError(nameof(form.DongY), "Vui lòng xác nhận đã đọc thông tin đăng ký.");
        if (!ModelState.IsValid) return View(form);
        try
        {
            var id = await registrations.CreateAsync(User, StudioId, form.GoiDichVuId, form.CachApDung, form.GhiChu, ct);
            TempData["ThanhCong"] = "Đã tiếp nhận yêu cầu đăng ký. Bạn có thể trao đổi với CSKH ngay bên dưới.";
            return RedirectToAction(nameof(ChiTietYeuCau), new { id });
        }
        catch (PhotographerException ex) { ModelState.AddModelError("", ex.Message); return View(form); }
        catch (DbUpdateException) { ModelState.AddModelError("", "Yêu cầu vừa được cập nhật. Hãy kiểm tra Đăng ký của tôi trước khi gửi lại."); return View(form); }
    }

    [HttpGet]
    public async Task<IActionResult> YeuCau(CancellationToken ct) =>
        View("~/Views/Shared/PlanRequests.cshtml", await Db.YeuCauDangKyGois.AsNoTracking()
            .Where(x => x.StudioId == StudioId).OrderByDescending(x => x.NgayTao).Take(100).ToListAsync(ct));

    [HttpGet]
    public async Task<IActionResult> ChiTietYeuCau(int id, CancellationToken ct)
    {
        var request = await Db.YeuCauDangKyGois.AsNoTracking().Include(x => x.DangKyGoi)
            .Include(x => x.LichSu).ThenInclude(x => x.NguoiDung)
            .SingleOrDefaultAsync(x => x.Id == id && x.StudioId == StudioId, ct);
        if (request == null) return NotFound();
        ViewData["PlanPreview"] = await registrations.PreviewAsync(StudioId, PlanRegistrationService.Terms(request), request.CachApDung, ct);
        return View("~/Views/Shared/PlanRequestDetail.cshtml", request);
    }

    [HttpPost]
    public async Task<IActionResult> XacNhanNangCap(int id, int phienBan, bool dongY, CancellationToken ct)
    {
        if (!await Db.YeuCauDangKyGois.AnyAsync(x => x.Id == id && x.StudioId == StudioId, ct)) return NotFound();
        try
        {
            if (!ModelState.IsValid) throw new PhotographerException("Dữ liệu xác nhận không hợp lệ.");
            await registrations.AcceptUpgradeAsync(User, id, phienBan, dongY, ct);
            TempData["ThanhCong"] = "Đã xác nhận nâng cấp. Vui lòng thanh toán theo hướng dẫn của CSKH để kích hoạt.";
        }
        catch (PhotographerException ex) { TempData["LoiYeuCau"] = ex.Message; }
        catch (DbUpdateException) { TempData["LoiYeuCau"] = "Yêu cầu vừa thay đổi. Vui lòng tải lại trang trước khi xác nhận."; }
        return RedirectToAction(nameof(ChiTietYeuCau), new { id });
    }

    [HttpPost]
    public async Task<IActionResult> HuyYeuCau(int id, int phienBan, CancellationToken ct)
    {
        if (!await Db.YeuCauDangKyGois.AnyAsync(x => x.Id == id && x.StudioId == StudioId, ct)) return NotFound();
        return await ThaoTacAsync(() => registrations.CancelAsync(User, id, phienBan, false, ct),
            "Đã xử lý hủy yêu cầu.", nameof(ChiTietYeuCau), "GoiDichVu", new { id });
    }

    [HttpGet] public async Task<IActionResult> Index(CancellationToken ct) => View(new GoiDichVuVM {
        CacGoiDangMo = (await Db.GoiDichVus.AsNoTracking().Where(x => x.DangHoatDong).ToListAsync(ct))
            .OrderBy(x => x.GiaDichVu == null).ThenBy(x => x.GiaDichVu).ThenBy(x => x.Id).ToList(),
        Goi = await albums.ActivePlanAsync(StudioId, ct), AlbumThangNay = await albums.MonthlyCountAsync(StudioId, ct),
        AlbumHoatDong=await albums.Quotas.ActiveAlbumCountAsync(StudioId,ct),
        SuDungThang=await albums.Quotas.UsageAsync(StudioId,ct),
        DungLuongDaDung=await new StorageQuotaService(Db).UsedAsync(StudioId,ct),DaDoiSoatDungLuong=StudioHienTai.DaDoiSoatDungLuong,
        LichSu = await Db.DangKyGois.AsNoTracking().Include(x => x.GoiDichVu).Where(x => x.StudioId == StudioId).OrderByDescending(x => x.NgayTao).Take(100).ToListAsync(ct)
    });
}
