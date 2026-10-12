using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
namespace EventPhotoFinder.Areas.Photographer.Controllers;
public class TaiKhoanController(UngDungDbContext db) : CoSoThoAnhController(db)
{
    [HttpGet] public IActionResult DoiMatKhau() => View(new DoiMatKhauVM());
    [HttpPost] public async Task<IActionResult> DoiMatKhau(DoiMatKhauVM model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        var user = StudioHienTai.NguoiDung; var hasher = new PasswordHasher<NguoiDung>();
        if (hasher.VerifyHashedPassword(user, user.MatKhauMaHoa, model.MatKhauHienTai) == PasswordVerificationResult.Failed)
        { ModelState.AddModelError(nameof(model.MatKhauHienTai), "Mật khẩu hiện tại không chính xác."); return View(model); }
        if (model.MatKhauMoi == model.MatKhauHienTai) { ModelState.AddModelError(nameof(model.MatKhauMoi), "Mật khẩu mới phải khác mật khẩu hiện tại."); return View(model); }
        user.MatKhauMaHoa = hasher.HashPassword(user, model.MatKhauMoi); user.PhienBanXacThuc++;
        await Db.SaveChangesAsync(ct); await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        TempData["ThongBao"] = "Đã đổi mật khẩu và thu hồi các phiên đăng nhập cũ. Vui lòng đăng nhập lại.";
        return RedirectToAction("DangNhap", "TaiKhoan", new { area = "" });
    }
}
