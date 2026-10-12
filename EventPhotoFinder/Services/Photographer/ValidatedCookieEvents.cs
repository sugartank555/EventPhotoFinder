using System.Security.Claims;
using EventPhotoFinder.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
namespace EventPhotoFinder.Services.Photographer;
public sealed class ValidatedCookieEvents(UngDungDbContext db) : CookieAuthenticationEvents
{
    public override async Task ValidatePrincipal(CookieValidatePrincipalContext context)
    {
        var principal = context.Principal;
        var id = int.TryParse(principal?.FindFirstValue(ClaimTypes.NameIdentifier), out var value) ? value : -1;
        var user = await db.NguoiDungs.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, context.HttpContext.RequestAborted);
        if (user == null || !user.DangHoatDong || principal?.FindFirstValue("AuthVersion") != user.PhienBanXacThuc.ToString() || principal.FindFirstValue(ClaimTypes.Role) != user.VaiTro.ToString())
        { context.RejectPrincipal(); await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme); }
    }
}
