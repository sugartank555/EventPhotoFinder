using System.Security.Claims;
using System.Text.Encodings.Web;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.ViewModels;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Controllers;

[Route("TaiKhoan")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public class TaiKhoanController : Controller
{
    private readonly UngDungDbContext _db;
    private readonly PasswordHasher<NguoiDung> _hasher = new();

    public TaiKhoanController(UngDungDbContext db) => _db = db;

    [AllowAnonymous]
    [HttpGet("DangNhap")]
    public IActionResult DangNhap(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return ChuyenTheoVaiTro();
        return View(new DangNhapViewModel { ReturnUrl = returnUrl });
    }

    [AllowAnonymous]
    [HttpPost("DangNhap")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting(EventPhotoFinder.Services.AccountRateLimits.Policy)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DangNhap(DangNhapViewModel model, CancellationToken ct = default)
    {
        if (!ModelState.IsValid) return DangNhapLoi(model);

        var email = model.Email.Trim().ToLowerInvariant();
        var user = await _db.NguoiDungs.SingleOrDefaultAsync(x => x.Email == email, ct);
        var ketQua = user is null
            ? PasswordVerificationResult.Failed
            : _hasher.VerifyHashedPassword(user, user.MatKhauMaHoa, model.MatKhau);

        if (user is null || !user.DangHoatDong || ketQua == PasswordVerificationResult.Failed)
        {
            ModelState.AddModelError(string.Empty, "Email hoặc mật khẩu không đúng, hoặc tài khoản đã bị khóa.");
            return DangNhapLoi(model);
        }

        if (ketQua == PasswordVerificationResult.SuccessRehashNeeded)
            user.MatKhauMaHoa = _hasher.HashPassword(user, model.MatKhau);

        user.LanDangNhapCuoi = DateTime.UtcNow;
        await _db.SaveChangesAsync(ct);
        ct.ThrowIfCancellationRequested();

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Name, user.HoTen),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Role, user.VaiTro.ToString()),
            new("AuthVersion", user.PhienBanXacThuc.ToString())
        };

        var principal = new ClaimsPrincipal(new ClaimsIdentity(
            claims, CookieAuthenticationDefaults.AuthenticationScheme));

        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            principal,
            new AuthenticationProperties
            {
                IsPersistent = model.GhiNho,
                AllowRefresh = true,
                ExpiresUtc = DateTimeOffset.UtcNow.AddHours(2)
            });

        if (!string.IsNullOrWhiteSpace(model.ReturnUrl) && Url.IsLocalUrl(model.ReturnUrl))
            return DangNhapThanhCong(model.ReturnUrl);

        return user.VaiTro == VaiTroNguoiDung.QuanTriVien
            ? DangNhapThanhCong(Url.Action("Index", "BangDieuKhien", new { area = "Admin" })!)
            : DangNhapThanhCong(Url.Action("Index", "BangDieuKhien", new { area = "Photographer" })!);
    }

    private bool DangNhapJson => Request.Headers.Accept.ToString().Split(',').Any(x => x.Trim() == "application/json");

    private IActionResult DangNhapLoi(DangNhapViewModel model) => DangNhapJson
        ? BadRequest(new { errors = ModelState.Values.SelectMany(x => x.Errors).Select(x =>
            string.IsNullOrEmpty(x.ErrorMessage) ? "Thông tin đăng nhập chưa hợp lệ." : x.ErrorMessage).ToArray() })
        : View("DangNhap", model);

    private IActionResult DangNhapThanhCong(string url)
    {
        if (!Url.IsLocalUrl(url)) throw new InvalidOperationException("Địa chỉ chuyển trang phải thuộc website.");
        return DangNhapJson ? Json(new { redirectUrl = Url.Content(url) }) : ChuyenTrang(url);
    }

    [AllowAnonymous]
    [HttpGet("DangKy")]
    public IActionResult DangKy()
    {
        if (User.Identity?.IsAuthenticated == true) return ChuyenTheoVaiTro();
        return View(new DangKyViewModel());
    }

    [AllowAnonymous]
    [HttpPost("DangKy")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting(EventPhotoFinder.Services.AccountRateLimits.Policy)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DangKy(DangKyViewModel model)
    {
        if (!ModelState.IsValid) return View(model);

        var email = model.Email.Trim().ToLowerInvariant();
        if (await _db.NguoiDungs.AnyAsync(x => x.Email == email))
        {
            ModelState.AddModelError(nameof(model.Email), "Email này đã được sử dụng.");
            return View(model);
        }

        var user = new NguoiDung
        {
            HoTen = model.HoTen.Trim(),
            Email = email,
            VaiTro = VaiTroNguoiDung.ThoAnh,
            DangHoatDong = true,
            PhienBanXacThuc = 1,
            NgayTao = DateTime.UtcNow
        };
        user.MatKhauMaHoa = _hasher.HashPassword(user, model.MatKhau);
        var studio = new Studio { TenStudio = model.TenStudio.Trim(), NguoiDung = user };
        _db.Studios.Add(studio);

        try
        {
            await _db.SaveChangesAsync();
        }
        catch (DbUpdateException)
        {
            // Ràng buộc unique Email vẫn bảo vệ khi có hai request đăng ký đồng thời.
            ModelState.AddModelError(nameof(model.Email), "Không thể tạo tài khoản. Email có thể đã được sử dụng.");
            return View(model);
        }

        TempData["ThongBao"] = "Đăng ký thành công! Hãy đăng nhập để tiếp tục.";
        return ChuyenTrang(Url.Action(nameof(DangNhap))!);
    }

    [Authorize]
    [HttpPost("DangXuat")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DangXuat()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return ChuyenTrang(Url.Action(nameof(DangNhap))!);
    }

    [AllowAnonymous]
    [HttpGet("TuChoiTruyCap")]
    public IActionResult TuChoiTruyCap() => View();

    private IActionResult ChuyenTheoVaiTro() => User.IsInRole("QuanTriVien")
        ? ChuyenTrang(Url.Action("Index", "BangDieuKhien", new { area = "Admin" })!)
        : ChuyenTrang(Url.Action("Index", "BangDieuKhien", new { area = "Photographer" })!);

    private IActionResult ChuyenTrang(string url)
    {
        if (!Url.IsLocalUrl(url)) throw new InvalidOperationException("Địa chỉ chuyển trang phải thuộc website.");
        // Explicit POST -> GET semantics and a typed HTML body keep account responses
        // unambiguous for mobile browsers and intermediaries handling empty redirects.
        var target = Url.Content(url);
        Response.Headers.Location = target;
        Response.Headers.CacheControl = "no-store";
        Response.Headers["X-Content-Type-Options"] = "nosniff";
        var html = $"<!doctype html><html lang=\"vi\"><head><meta charset=\"utf-8\"><meta name=\"viewport\" content=\"width=device-width,initial-scale=1\"><title>Chuyển trang</title></head><body><p>Đang chuyển trang. <a href=\"{HtmlEncoder.Default.Encode(target)}\">Tiếp tục</a></p></body></html>";
        return new ContentResult
        {
            Content = html,
            ContentType = "text/html; charset=utf-8",
            StatusCode = HttpMethods.IsPost(Request.Method) ? StatusCodes.Status303SeeOther : StatusCodes.Status302Found
        };
    }
}
