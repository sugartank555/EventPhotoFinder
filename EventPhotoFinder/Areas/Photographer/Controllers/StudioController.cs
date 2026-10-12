using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.Mvc;
namespace EventPhotoFinder.Areas.Photographer.Controllers;
public class StudioController(UngDungDbContext db, PrivatePhotoStorage storage) : CoSoThoAnhController(db)
{
    [HttpGet] public IActionResult Index() => View(new StudioVM { TenStudio = StudioHienTai.TenStudio, ThongTinLienHe = StudioHienTai.ThongTinLienHe, CoLogo = StudioHienTai.DuongDanLogo != null });
    [HttpGet] public async Task<IActionResult> Logo(CancellationToken ct)
    {
        var url=await storage.GetRemoteUrlAsync(StudioHienTai.DuongDanLogo,null,ct);if(url!=null)return Redirect(url);
        var path = await storage.GetLocalPathAsync(StudioHienTai.DuongDanLogo,ct);
        return path == null || !System.IO.File.Exists(path) ? NotFound() : PhysicalFile(path, "image/png");
    }
    [HttpPost, RequestSizeLimit(3 * 1024 * 1024), RequestFormLimits(MultipartBodyLengthLimit = 3 * 1024 * 1024)]
    public async Task<IActionResult> Index(StudioVM model, CancellationToken ct)
    {
        model.CoLogo = StudioHienTai.DuongDanLogo != null;
        if (model.XoaLogo && model.Logo != null) ModelState.AddModelError("Logo", "Chọn xóa logo hoặc tải logo mới, không thực hiện đồng thời.");
        if (!ModelState.IsValid) return View(model);
        var oldLogo = StudioHienTai.DuongDanLogo; string? newLogo = null;
        try
        {
            if (model.Logo != null) newLogo = await storage.SaveLogoAsync(StudioId, model.Logo, ct);
            StudioHienTai.TenStudio = model.TenStudio.Trim(); StudioHienTai.ThongTinLienHe = model.ThongTinLienHe?.Trim();
            if (newLogo != null || model.XoaLogo) StudioHienTai.DuongDanLogo = newLogo;
            await Db.SaveChangesAsync(ct);
        }
        catch (PhotographerException ex) { ModelState.AddModelError(nameof(model.Logo), ex.Message); return View(model); }
        catch { if (newLogo != null) await storage.DeleteLogoAsync(newLogo, StudioId); throw; }
        if (oldLogo != StudioHienTai.DuongDanLogo) await storage.DeleteLogoAsync(oldLogo, StudioId);
        TempData["ThanhCong"] = "Đã cập nhật hồ sơ studio."; return RedirectToAction(nameof(Index));
    }
}

