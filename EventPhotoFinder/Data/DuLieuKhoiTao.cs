
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Data;

public static class DuLieuKhoiTao
{
    public static async Task TaoAdminAsync(
        IServiceProvider services)
    {
        using var scope = services.CreateScope();

        var db = scope.ServiceProvider
            .GetRequiredService<UngDungDbContext>();

        var config = scope.ServiceProvider
            .GetRequiredService<IConfiguration>();

        // Chỉ tạo Admin khi chưa có
        bool daCoAdmin = await db.NguoiDungs
            .AnyAsync(x =>
                x.VaiTro == VaiTroNguoiDung.QuanTriVien);

        if (daCoAdmin)
            return;

        string? email = config["AdminSeed:Email"];
        string? matKhau = config["AdminSeed:Password"];

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrWhiteSpace(matKhau))
        {
            throw new InvalidOperationException(
                "Chua cau hinh AdminSeed:Email " +
                "va AdminSeed:Password trong User Secrets.");
        }

        email = email.Trim().ToLowerInvariant();

        if (matKhau.Length < 12)
        {
            throw new InvalidOperationException(
                "Mat khau Admin phai co it nhat 12 ky tu.");
        }

        if (await db.NguoiDungs
            .AnyAsync(x => x.Email == email))
        {
            throw new InvalidOperationException(
                "Email Admin da duoc su dung " +
                "boi mot tai khoan khac.");
        }

        var admin = new NguoiDung
        {
            HoTen = "Quan tri he thong",
            Email = email,
            VaiTro = VaiTroNguoiDung.QuanTriVien,
            DangHoatDong = true,
            NgayTao = DateTime.UtcNow,
            PhienBanXacThuc = 1
        };

        // Dùng PasswordHasher để tạo hash an toàn.
        // Không sử dụng IdentityUser hay IdentityDbContext.
        var hasher = new PasswordHasher<NguoiDung>();

        admin.MatKhauMaHoa =
            hasher.HashPassword(admin, matKhau);

        db.NguoiDungs.Add(admin);
        await db.SaveChangesAsync();
    }
}
