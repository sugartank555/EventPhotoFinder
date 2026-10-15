using System.Net;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Fact]
    public async Task PhotographerPagesShowGrantedTermsWhileCatalogShowsCurrentOffers()
    {
        await ConfigurePlanAsync(p =>
        {
            p.TenGoi = "Granted studio package";
            p.GiaDichVu = 123000;
            p.SoNgayHieuLuc = 365;
            p.DungLuongToiDaBytes = 5L * 1073741824;
            p.SoAlbumHoatDongToiDa = null;
            p.SoAnhQuetKhuonMatMoiThang = 12000;
            p.SoLuotTimKhuonMatMoiThang = 3000;
            p.ChoPhepTimKhuonMat = true;
        });
        await ConfigurePlanAsync(p => { p.TenGoi = "Current catalog package"; p.GiaDichVu = 999000; }, false);

        foreach (var path in new[] { "/Photographer/GoiDichVu", "/Photographer/BangDieuKhien", "/Photographer/Album/TaoMoi" })
        {
            var html = WebUtility.HtmlDecode(await _client.GetStringAsync(path));
            Assert.Contains("Granted studio package", html);
            Assert.Contains("123.000 ₫", html);
            Assert.Contains("5 GiB", html);
            Assert.Contains("12.000", html);
            Assert.Contains("3.000", html);
            Assert.Contains("Không giới hạn", html);
        }
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync("/Photographer/GoiDichVu"));
        Assert.Contains("Current catalog package", page);
        Assert.Contains("999.000 ₫", page);

        await ConfigurePlanAsync(p => p.DangHoatDong = false, false);
        page = WebUtility.HtmlDecode(await _client.GetStringAsync("/Photographer/GoiDichVu"));
        Assert.Contains("Granted studio package", page);
        Assert.DoesNotContain("Current catalog package", page);
        Assert.Contains("Chưa có gói đang mở bán", page);
    }

    [Fact]
    public async Task PhotographerWithoutSubscriptionCanCompareOffersWithoutInventedFaceBenefits()
    {
        await ConfigurePlanAsync(p =>
        {
            p.TenGoi = "Free studio package";
            p.GiaDichVu = 0;
            p.DungLuongToiDaBytes = 0;
            p.ChoPhepTimKhuonMat = false;
            p.SoAnhQuetKhuonMatMoiThang = null;
            p.SoLuotTimKhuonMatMoiThang = null;
        });
        using (var scope = _server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            db.DangKyGois.RemoveRange(await db.DangKyGois.ToListAsync());
            db.GoiDichVus.Add(new GoiDichVu { TenGoi = "Withdrawn package", DangHoatDong = false });
            await db.SaveChangesAsync();
        }
        var html = WebUtility.HtmlDecode(await _client.GetStringAsync("/Photographer/GoiDichVu"));
        Assert.Contains("Chưa có gói dịch vụ còn hiệu lực", html);
        Assert.Contains("Free studio package", html);
        Assert.Contains("Miễn phí", html);
        Assert.Contains("0 GiB", html);
        Assert.Contains("<dt>Quét ảnh khuôn mặt / tháng</dt><dd>Không hỗ trợ</dd>", html);
        Assert.Contains("<dt>Tìm bằng selfie / tháng</dt><dd>Không hỗ trợ</dd>", html);
        Assert.DoesNotContain("Withdrawn package", html);
    }
}
