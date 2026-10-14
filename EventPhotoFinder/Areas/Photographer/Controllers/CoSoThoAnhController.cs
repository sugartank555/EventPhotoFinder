using System.Security.Claims;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Areas.Photographer.Controllers;
[Area("Photographer"), Authorize(Policy = "ChiThoAnh"), AutoValidateAntiforgeryToken]
public abstract class CoSoThoAnhController(UngDungDbContext db) : Controller
{
    protected UngDungDbContext Db { get; } = db;
    protected Studio StudioHienTai { get; private set; } = null!;
    protected int StudioId => StudioHienTai.Id;
    protected int MaNguoiDung => int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : -1;
    protected Task<Album?> LayAlbumAsync(int id, CancellationToken ct) => Db.Albums.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.StudioId == StudioId && x.TrangThai != TrangThaiAlbum.DangXoa, ct);
    public override async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        Response.Headers["Referrer-Policy"] = "no-referrer";
        var studio = await Db.Studios.Include(x => x.NguoiDung).FirstOrDefaultAsync(x => x.NguoiDungId == MaNguoiDung, context.HttpContext.RequestAborted);
        if (studio == null || !studio.NguoiDung.DangHoatDong || studio.NguoiDung.VaiTro != VaiTroNguoiDung.ThoAnh || User.FindFirstValue("AuthVersion") != studio.NguoiDung.PhienBanXacThuc.ToString())
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            context.Result = RedirectToAction("DangNhap", "TaiKhoan", new { area = "" });
            return;
        }
        StudioHienTai = studio;
        ViewData["TenStudio"] = studio.TenStudio;
        await next();
    }
    protected async Task<IActionResult> ThaoTacAsync(Func<Task> action, string success, string redirectAction, string redirectController, object? route = null)
    {
        try { await action(); TempData["ThanhCong"] = success; }
        catch (PhotographerException ex) { TempData["Loi"] = ex.Message; }
        return RedirectToAction(redirectAction, redirectController, route);
    }
}

