using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Photographer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    private static ClaimsPrincipal PlanActor(int id, bool admin = false) => new(new ClaimsIdentity(new[] {
        new Claim(ClaimTypes.NameIdentifier, id.ToString()), new Claim(ClaimTypes.Role, admin ? "QuanTriVien" : "ThoAnh"),
        new Claim("AuthVersion", "1") }, "Test"));

    private async Task<int> PlanOfferAsync(bool quoteRequired = false)
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        if (!await db.NguoiDungs.AnyAsync(x => x.Id == 3))
            db.NguoiDungs.Add(new NguoiDung { Id = 3, HoTen = "CSKH", Email = "admin@example.test", MatKhauMaHoa = "unused", VaiTro = VaiTroNguoiDung.QuanTriVien });
        var offer = new GoiDichVu { TenGoi = "Professional order", GiaDichVu = quoteRequired ? null : 599000,
            SoNgayHieuLuc = 365, SoAlbumToiDaMoiThang = 50, SoAnhToiDaMoiAlbum = 1500, SoNgayLuuToiDa = 90 };
        db.GoiDichVus.Add(offer);
        await db.SaveChangesAsync();
        return offer.Id;
    }

    private async Task<T> RegistrationAsync<T>(Func<PlanRegistrationService, Task<T>> action)
    {
        using var scope = _server.Services.CreateScope();
        return await action(scope.ServiceProvider.GetRequiredService<PlanRegistrationService>());
    }
    private async Task RegistrationAsync(Func<PlanRegistrationService, Task> action)
    {
        using var scope = _server.Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<PlanRegistrationService>());
    }
    private async Task<YeuCauDangKyGoi> PlanRequestAsync(int id)
    {
        using var scope = _server.Services.CreateScope();
        return await scope.ServiceProvider.GetRequiredService<UngDungDbContext>().YeuCauDangKyGois.AsNoTracking()
            .Include(x => x.DangKyGoi).Include(x => x.LichSu).SingleAsync(x => x.Id == id);
    }

    [Fact]
    public async Task RegistrationFreezesOfferDeduplicatesAndDoesNotGrantBeforeConfirmedPayment()
    {
        var planId = await PlanOfferAsync();
        var id = await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, planId, CachApDungGoi.SauGoiHienTai, "Tư vấn giúp tôi", default));
        Assert.Equal(id, await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, planId, CachApDungGoi.ThayNgay, "retry", default)));
        using (var scope = _server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            Assert.Single(await db.YeuCauDangKyGois.ToListAsync());
            Assert.Single(await db.TinNhanChats.ToListAsync());
            Assert.Single(await db.DangKyGois.ToListAsync());
            var plan = await db.GoiDichVus.SingleAsync(x => x.Id == planId);
            plan.TenGoi = "Changed after request"; plan.SoNgayHieuLuc = 30; plan.SoAlbumToiDaMoiThang = 1; plan.GiaDichVu = 999000;
            await db.SaveChangesAsync();
        }
        await RegistrationAsync(s => s.QuoteAsync(PlanActor(3, true), id, 0, 550000, "Chuyển khoản theo mã yêu cầu", default));
        var request = await PlanRequestAsync(id);
        Assert.Equal(599000m, request.GiaDeXuat);
        Assert.Equal(550000m, request.GiaChot);
        Assert.Null(request.DangKyGoiId);
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), id, 1, "BANK-100", false, default)));
        await RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), id, 1, "BANK-100", true, default));
        request = await PlanRequestAsync(id);
        Assert.Equal(TrangThaiYeuCauGoi.DaKichHoat, request.TrangThai);
        Assert.Equal(3, request.LichSu.Count);
        Assert.Equal(365, (request.DangKyGoi!.NgayHetHan - request.DangKyGoi.NgayBatDau).TotalDays);
        var granted = PlanSnapshot.Effective(request.DangKyGoi);
        Assert.Equal("Professional order", granted.TenGoi);
        Assert.Equal(50, granted.SoAlbumToiDaMoiThang);
        Assert.Equal(550000m, granted.GiaDichVu);
        // Retried activation with an old form is idempotent.
        await RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), id, 1, "BANK-100", true, default));
        using var check = _server.Services.CreateScope();
        var result = check.ServiceProvider.GetRequiredService<UngDungDbContext>();
        Assert.Equal(2, await result.DangKyGois.CountAsync());
        Assert.Equal(3, await result.TinNhanChats.CountAsync());
        var old = await result.DangKyGois.SingleAsync(x => x.Id != request.DangKyGoiId);
        Assert.Equal(old.NgayHetHan, request.DangKyGoi.NgayBatDau);
        Assert.Equal(TrangThaiDangKyGoi.HoatDong, old.TrangThai);
    }

    [Fact]
    public async Task RegistrationRejectsCrossStudioForgedAdminAndStaleQuote()
    {
        var plan = await PlanOfferAsync();
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioB, plan, 0, null, default)));
        var id = await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, plan, 0, null, default));
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.CancelAsync(PlanActor(2), id, 0, false, default)));
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.QuoteAsync(PlanActor(1, true), id, 0, 100, "pay", default)));
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), id, 0, "BANK-100", true, default)));
        await RegistrationAsync(s => s.QuoteAsync(PlanActor(3, true), id, 0, 100, "pay", default));
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.QuoteAsync(PlanActor(3, true), id, 0, 200, "changed", default)));
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.CancelAsync(PlanActor(1), id, 0, false, default)));
        Assert.Equal(100m, (await PlanRequestAsync(id)).GiaChot);
    }

    [Fact]
    public async Task ExpiredQuoteCannotActivateAndNewRequestCanBeSubmitted()
    {
        var plan = await PlanOfferAsync();
        var id = await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, plan, 0, null, default));
        await RegistrationAsync(s => s.QuoteAsync(PlanActor(3, true), id, 0, 100, "pay", default));
        using (var scope = _server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            (await db.YeuCauDangKyGois.FindAsync(id))!.HanThanhToan = DateTime.UtcNow.AddSeconds(-1);
            await db.SaveChangesAsync();
        }
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), id, 1, "BANK-100", true, default)));
        var next = await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, plan, 0, null, default));
        Assert.NotEqual(id, next);
        Assert.Equal(TrangThaiYeuCauGoi.HetHan, (await PlanRequestAsync(id)).TrangThai);
        Assert.Null((await PlanRequestAsync(id)).DangKyGoiId);
    }

    [Fact]
    public async Task TransactionReferenceCannotBeUsedTwiceAndImmediateChangeEndsOldPlan()
    {
        var plan = await PlanOfferAsync();
        var id = await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, plan, CachApDungGoi.ThayNgay, null, default));
        await RegistrationAsync(s => s.QuoteAsync(PlanActor(3, true), id, 0, 100, "pay", default));
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), id, 1, "bank-100", true, default)));
        await RegistrationAsync(s => s.AcceptUpgradeAsync(PlanActor(1), id, 1, true, default));
        await RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), id, 2, "bank-100", true, default));
        var first = await PlanRequestAsync(id);
        using (var scope = _server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            var old = await db.DangKyGois.SingleAsync(x => x.Id != first.DangKyGoiId);
            Assert.Equal(TrangThaiDangKyGoi.DaHuy, old.TrangThai);
            Assert.Equal(old.NgayHetHan, first.DangKyGoi!.NgayBatDau);
        }
        var next = await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, plan, 0, null, default));
        await RegistrationAsync(s => s.QuoteAsync(PlanActor(3, true), next, 0, 100, "pay", default));
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), next, 1, "BANK-100", true, default)));
        Assert.Null((await PlanRequestAsync(next)).DangKyGoiId);
        await RegistrationAsync(s => s.CancelAsync(PlanActor(1), next, 1, false, default));
        Assert.Equal(TrangThaiYeuCauGoi.DaHuy, (await PlanRequestAsync(next)).TrangThai);
    }

    [Fact]
    public async Task FreeAndQuotedOffersStillRequireExplicitAdminConfirmation()
    {
        var plan = await PlanOfferAsync(true);
        var id = await RegistrationAsync(s => s.CreateAsync(PlanActor(2), _studioB, plan, 0, null, default));
        Assert.Null((await PlanRequestAsync(id)).GiaDeXuat);
        await RegistrationAsync(s => s.QuoteAsync(PlanActor(3, true), id, 0, 0, "Miễn phí theo thỏa thuận", default));
        await RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), id, 1, null, true, default));
        var request = await PlanRequestAsync(id);
        Assert.Equal(TrangThaiYeuCauGoi.DaKichHoat, request.TrangThai);
        Assert.Equal(0, PlanSnapshot.Effective(request.DangKyGoi!).GiaDichVu);
        Assert.InRange(request.DangKyGoi!.NgayBatDau, DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow);
    }

    [Fact]
    public async Task RegistrationPagesRequireConsentCsrfAndStudioOwnershipAndShowInlineChat()
    {
        var plan = await PlanOfferAsync();
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync($"/Photographer/GoiDichVu/DangKy?goiDichVuId={plan}"));
        Assert.Contains("Professional order", page);
        Assert.Contains("Gửi yêu cầu đăng ký", page);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync("/Photographer/GoiDichVu/DangKy", new FormUrlEncodedContent(new Dictionary<string,string> { ["GoiDichVuId"] = plan.ToString() }))).StatusCode);
        var withoutConsent = await PostAsync("/Photographer/GoiDichVu/DangKy", new() { ["GoiDichVuId"] = plan.ToString() });
        Assert.Equal(HttpStatusCode.OK, withoutConsent.StatusCode);
        Assert.Contains("xác nhận đã đọc", WebUtility.HtmlDecode(await withoutConsent.Content.ReadAsStringAsync()));
        var posted = await PostAsync("/Photographer/GoiDichVu/DangKy", new() { ["GoiDichVuId"] = plan.ToString(), ["DongY"] = "true", ["GiaChot"] = "1" });
        Assert.Equal(HttpStatusCode.Redirect, posted.StatusCode);
        var detail = WebUtility.HtmlDecode(await _client.GetStringAsync(posted.Headers.Location));
        Assert.Contains("Chờ tư vấn", detail);
        Assert.Contains("data-chat data-admin=\"false\"", detail);
        Assert.DoesNotContain("name=\"daNhanDuTien\"", detail);
        Assert.Contains("Đăng ký của tôi", WebUtility.HtmlDecode(await _client.GetStringAsync("/Photographer/GoiDichVu/YeuCau")));
        var otherId = await RegistrationAsync(s => s.CreateAsync(PlanActor(2), _studioB, plan, 0, null, default));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/Photographer/GoiDichVu/ChiTietYeuCau/{otherId}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync($"/Photographer/GoiDichVu/HuyYeuCau/{otherId}")).StatusCode);
        using var request = new HttpRequestMessage(HttpMethod.Get, "/Admin/YeuCauGoi");
        request.Headers.Add("X-TestAdmin", "1");
        var admin = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK, admin.StatusCode);
        Assert.Contains("Studio B", WebUtility.HtmlDecode(await admin.Content.ReadAsStringAsync()));
    }

    [Fact]
    public async Task RegistrationAdminPagesQuoteAndActivateThroughProtectedForms()
    {
        var plan = await PlanOfferAsync();
        var id = await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, plan, 0, null, default));
        _client.DefaultRequestHeaders.Add("X-TestAdmin", "1");
        _client.DefaultRequestHeaders.Add("X-TestUserId", "3");
        var response = await _client.GetAsync($"/Admin/YeuCauGoi/ChiTiet/{id}");
        response.EnsureSuccessStatusCode();
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("data-photographer-id=\"1\"", html);
        Assert.Contains("data-admin-notifications", html);
        Assert.Contains($"data-registration-id=\"{id}\"", html);
        Assert.DoesNotContain("data-admin-chat-presence", html);
        Assert.Contains("data-sidebar-count=\"registrations\"", html);
        Assert.Contains("Chốt giá và gửi khách", html);
        var token = Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value;
        var cookie = string.Join("; ", response.Headers.GetValues("Set-Cookie").Select(x => x.Split(';')[0]));
        Assert.NotEmpty(token);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync("/Admin/YeuCauGoi/ChotGia", new FormUrlEncodedContent(new Dictionary<string,string> { ["id"] = id.ToString() }))).StatusCode);
        async Task<HttpResponseMessage> AdminPost(string action, Dictionary<string,string> fields)
        {
            fields["__RequestVerificationToken"] = token; fields["id"] = id.ToString();
            using var post = new HttpRequestMessage(HttpMethod.Post, $"/Admin/YeuCauGoi/{action}") { Content = new FormUrlEncodedContent(fields) };
            post.Headers.Add("Cookie", cookie);
            return await _client.SendAsync(post);
        }
        Assert.Equal(HttpStatusCode.Redirect, (await AdminPost("ChotGia", new() { ["phienBan"] = "0", ["giaChot"] = "500000", ["huongDan"] = "Thanh toán theo nội dung DK" })).StatusCode);
        Assert.Equal(500000m, (await PlanRequestAsync(id)).GiaChot);
        Assert.Equal(HttpStatusCode.Redirect, (await AdminPost("KichHoat", new() { ["phienBan"] = "1", ["maGiaoDich"] = "BANK-HTTP-1", ["daNhanDuTien"] = "true" })).StatusCode);
        var granted = await PlanRequestAsync(id);
        Assert.Equal(TrangThaiYeuCauGoi.DaKichHoat, granted.TrangThai);
        Assert.NotNull(granted.DangKyGoiId);
        Assert.Contains(granted.LichSu, x => x.NguoiDungId == 3);
    }

    [Fact]
    public async Task UpgradeShowsQuoteAndNewTermAndRequiresOwnerConsentThroughProtectedForm()
    {
        var plan = await PlanOfferAsync();
        var page = WebUtility.HtmlDecode(await _client.GetStringAsync($"/Photographer/GoiDichVu/DangKy?goiDichVuId={plan}"));
        var immediateOption = Regex.Match(page, "<option[^>]*value=\"1\"[^>]*>").Value;
        Assert.Contains("selected=\"selected\"", immediateOption);
        Assert.Contains("Gói hiện tại:", page);
        Assert.Contains("hạn mới dự kiến", page);
        var id = await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, plan, CachApDungGoi.ThayNgay, null, default));
        await RegistrationAsync(s => s.QuoteAsync(PlanActor(3, true), id, 0, 123456, "Phí nâng cấp đã thống nhất", default));
        var detail = WebUtility.HtmlDecode(await _client.GetStringAsync($"/Photographer/GoiDichVu/ChiTietYeuCau/{id}"));
        Assert.Contains("Phí nâng cấp cần thanh toán", detail);
        Assert.Contains(PlanDisplay.Price(123456), detail);
        Assert.Contains("365 ngày từ lúc kích hoạt", detail.Replace("<strong>", "").Replace("</strong>", ""));
        Assert.Contains("Xác nhận phí và thời hạn nâng cấp", detail);
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.AcceptUpgradeAsync(PlanActor(2), id, 1, true, default)));
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.AcceptUpgradeAsync(PlanActor(1), id, 1, false, default)));
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync("/Photographer/GoiDichVu/XacNhanNangCap", new FormUrlEncodedContent(new Dictionary<string,string> { ["id"] = id.ToString(), ["phienBan"] = "1", ["dongY"] = "true" }))).StatusCode);
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync("/Photographer/GoiDichVu/XacNhanNangCap", new() { ["id"] = id.ToString(), ["phienBan"] = "1", ["dongY"] = "true" })).StatusCode);
        var request = await PlanRequestAsync(id);
        Assert.NotNull(request.NgayKhachXacNhan);
        Assert.Null(request.DangKyGoiId);
        await RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), id, 2, "UPGRADE-HTTP", true, default));
        await RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), id, 2, "UPGRADE-HTTP", true, default));
        request = await PlanRequestAsync(id);
        Assert.Equal(365, (request.DangKyGoi!.NgayHetHan - request.DangKyGoi.NgayBatDau).TotalDays);
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        Assert.Single(await db.DangKyGois.Where(x => x.StudioId == _studioA && x.TrangThai == TrangThaiDangKyGoi.HoatDong).ToListAsync());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UpgradeRejectsChangedSubscriptionBeforeOrAfterCustomerConsent(bool acceptBeforeChange)
    {
        var plan = await PlanOfferAsync();
        var id = await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, plan, CachApDungGoi.ThayNgay, null, default));
        await RegistrationAsync(s => s.QuoteAsync(PlanActor(3, true), id, 0, 0, "Miễn phí nâng cấp", default));
        if (acceptBeforeChange) await RegistrationAsync(s => s.AcceptUpgradeAsync(PlanActor(1), id, 1, true, default));
        using (var scope = _server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            var current = await db.DangKyGois.SingleAsync(x => x.StudioId == _studioA);
            current.TrangThai = TrangThaiDangKyGoi.DaHuy;
            db.DangKyGois.Add(new DangKyGoi { StudioId = _studioA, GoiDichVuId = plan, NgayBatDau = DateTime.UtcNow.AddMinutes(-1), NgayHetHan = DateTime.UtcNow.AddDays(20) });
            await db.SaveChangesAsync();
        }
        if (acceptBeforeChange)
            await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), id, 2, null, true, default)));
        else
            await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.AcceptUpgradeAsync(PlanActor(1), id, 1, true, default)));
        Assert.Null((await PlanRequestAsync(id)).DangKyGoiId);
    }

    [Fact]
    public async Task ImmediateRegistrationCannotCancelPreviouslyPurchasedFutureSubscription()
    {
        var plan = await PlanOfferAsync();
        var renewal = await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, plan, 0, null, default));
        await RegistrationAsync(s => s.QuoteAsync(PlanActor(3, true), renewal, 0, 100, "pay", default));
        await RegistrationAsync(s => s.ActivateAsync(PlanActor(3, true), renewal, 1, "BANK-FUTURE", true, default));
        var change = await RegistrationAsync(s => s.CreateAsync(PlanActor(1), _studioA, plan, CachApDungGoi.ThayNgay, null, default));
        await Assert.ThrowsAsync<PhotographerException>(() => RegistrationAsync(s => s.QuoteAsync(PlanActor(3, true), change, 0, 100, "pay", default)));
        Assert.Equal(TrangThaiYeuCauGoi.ChoTuVan, (await PlanRequestAsync(change)).TrangThai);
        Assert.Null((await PlanRequestAsync(change)).DangKyGoiId);
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        Assert.Equal(2, await db.DangKyGois.CountAsync(x => x.TrangThai == TrangThaiDangKyGoi.HoatDong));
    }
}
