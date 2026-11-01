using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Areas.Admin.Controllers;

[Area("Admin"), Authorize(Policy = "ChiQuanTriVien"), AutoValidateAntiforgeryToken]
public sealed class YeuCauGoiController(UngDungDbContext db, PlanRegistrationService registrations) : Controller
{
    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index(TrangThaiYeuCauGoi? trangThai, CancellationToken ct)
    {
        var q = db.YeuCauDangKyGois.AsNoTracking().Include(x => x.Studio).AsQueryable();
        if (trangThai == TrangThaiYeuCauGoi.HetHan)
            q = q.Where(x => x.TrangThai == trangThai || (x.TrangThai == TrangThaiYeuCauGoi.ChoThanhToan && x.HanThanhToan <= DateTime.UtcNow));
        else if (trangThai == TrangThaiYeuCauGoi.ChoThanhToan)
            q = q.Where(x => x.TrangThai == trangThai && x.HanThanhToan > DateTime.UtcNow);
        else if (trangThai.HasValue) q = q.Where(x => x.TrangThai == trangThai);
        ViewData["AdminRequest"] = true;
        return View("~/Views/Shared/PlanRequests.cshtml", await q.OrderByDescending(x => x.NgayTao).Take(200).ToListAsync(ct));
    }

    [HttpGet, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> ChiTiet(int id, CancellationToken ct)
    {
        var request = await db.YeuCauDangKyGois.AsNoTracking().Include(x => x.Studio).Include(x => x.DangKyGoi)
            .Include(x => x.LichSu).ThenInclude(x => x.NguoiDung).SingleOrDefaultAsync(x => x.Id == id, ct);
        ViewData["AdminRequest"] = true;
        if (request != null)
            ViewData["PlanPreview"] = await registrations.PreviewAsync(request.StudioId, PlanRegistrationService.Terms(request), request.CachApDung, ct);
        return request == null ? NotFound() : View("~/Views/Shared/PlanRequestDetail.cshtml", request);
    }

    [HttpPost]
    public Task<IActionResult> ChotGia(int id, int phienBan, decimal? giaChot, string? huongDan, CancellationToken ct) =>
        RunAsync(id, () => giaChot.HasValue && ModelState.IsValid
            ? registrations.QuoteAsync(User, id, phienBan, giaChot.Value, huongDan ?? "", ct)
            : throw new PhotographerException("Giá chốt không hợp lệ."), "Đã chốt giá và gửi hướng dẫn thanh toán.");

    [HttpPost]
    public Task<IActionResult> KichHoat(int id, int phienBan, string? maGiaoDich, bool daNhanDuTien, CancellationToken ct) =>
        RunAsync(id, () => ModelState.IsValid ? registrations.ActivateAsync(User, id, phienBan, maGiaoDich, daNhanDuTien, ct)
            : throw new PhotographerException("Dữ liệu xác nhận không hợp lệ."), "Đã xác nhận thanh toán và cấp gói.");

    [HttpPost]
    public Task<IActionResult> Huy(int id, int phienBan, CancellationToken ct) =>
        RunAsync(id, () => registrations.CancelAsync(User, id, phienBan, true, ct), "Đã xử lý hủy yêu cầu.");

    private async Task<IActionResult> RunAsync(int id, Func<Task> action, string success)
    {
        try { await action(); TempData["ThongBao"] = success; }
        catch (PhotographerException ex) { TempData["LoiYeuCau"] = ex.Message; }
        catch (DbUpdateException) { TempData["LoiYeuCau"] = "Yêu cầu hoặc mã giao dịch đã được xử lý. Vui lòng tải lại và kiểm tra trước khi thử lại."; }
        return RedirectToAction(nameof(ChiTiet), new { id });
    }
}
