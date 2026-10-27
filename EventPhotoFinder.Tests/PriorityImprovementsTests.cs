using System.Net;
using System.Xml.Linq;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Options;
using EventPhotoFinder.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Fact]
    public async Task SeoUsesConfiguredDomainAndOnlyPublicPages()
    {
        _client.DefaultRequestHeaders.Add("X-Anonymous","true");
        _server.Services.GetRequiredService<IOptions<PhotographerOptions>>().Value.PublicBaseUrl="https://cdshot.id.vn";
        _client.DefaultRequestHeaders.Host="untrusted.example";
        var xml=XDocument.Parse(await _client.GetStringAsync("/sitemap.xml"));
        XNamespace ns="http://www.sitemaps.org/schemas/sitemap/0.9";
        Assert.Equal(new[]{"https://cdshot.id.vn/","https://cdshot.id.vn/Home/Privacy","https://cdshot.id.vn/Home/Support"},xml.Descendants(ns+"loc").Select(x=>x.Value));
        var html=await _client.GetStringAsync("/Home/Privacy?campaign=test");
        Assert.Contains("rel=\"canonical\" href=\"https://cdshot.id.vn/Home/Privacy\"",html);
        Assert.DoesNotContain("untrusted.example",html);
        var robots=await _client.GetStringAsync("/robots.txt");
        Assert.Contains("Disallow: /a/",robots);Assert.Contains("Sitemap: https://cdshot.id.vn/sitemap.xml",robots);
        Assert.Contains("Hỗ trợ tìm ảnh",WebUtility.HtmlDecode(await _client.GetStringAsync("/Home/Support")));
    }

    [Fact]
    public async Task ExpiryAlertsAndFiltersRespectOwnershipAndActualExpiry()
    {
        using(var scope=_server.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            var a=await db.Albums.SingleAsync(x=>x.Id==_albumA);a.NgayHetHan=DateTime.UtcNow.AddDays(2);
            var b=await db.Albums.SingleAsync(x=>x.Id==_albumB);b.NgayHetHan=DateTime.UtcNow.AddDays(1);
            var plan=await db.DangKyGois.SingleAsync();plan.NgayHetHan=DateTime.UtcNow.AddDays(3);
            await db.SaveChangesAsync();
        }
        var dashboard=WebUtility.HtmlDecode(await _client.GetStringAsync("/Photographer/BangDieuKhien"));
        Assert.Contains("1 album hết hạn trong 7 ngày tới",dashboard);Assert.Contains("sắp hết hạn ngày",dashboard);
        Assert.Contains("/Photographer/Album/ChinhSua/"+_albumA,dashboard);Assert.DoesNotContain("Album B",dashboard);
        var list=await _client.GetStringAsync("/Photographer/Album?thoiHan=sap-het-han");
        Assert.Contains("Album A",list);Assert.DoesNotContain("Album B",list);
        Assert.DoesNotContain("Album A",await _client.GetStringAsync("/Photographer/Album?thoiHan=het-han"));
        using(var scope=_server.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            (await db.Albums.SingleAsync(x=>x.Id==_albumA)).NgayHetHan=DateTime.UtcNow.AddMinutes(-1);await db.SaveChangesAsync();
        }
        Assert.DoesNotContain("Album A",await _client.GetStringAsync("/Photographer/Album?thoiHan=sap-het-han"));
        Assert.Contains("Album A",await _client.GetStringAsync("/Photographer/Album?thoiHan=het-han"));
    }

    [Fact]
    public async Task ConfiguredContactAndBackupAreRenderedAsText()
    {
        var info=_server.Services.GetRequiredService<IOptions<WebsiteOptions>>().Value;
        info.OperatorName="Studio <script>unsafe</script>";info.PrivacyEmail="privacy@example.test";info.BackupNotice="Bản sao lưu được xử lý theo chính sách đã xác nhận.";
        _client.DefaultRequestHeaders.Add("X-Anonymous","true");
        var html=await _client.GetStringAsync("/Home/Privacy");
        Assert.DoesNotContain("<script>unsafe</script>",html);
        Assert.Contains("mailto:privacy@example.test",html);
        Assert.Contains("Dữ liệu sao lưu",WebUtility.HtmlDecode(html));
    }

    [Fact]
    public async Task WeakRegistrationIsRejectedOnServerAndLegacyLoginStillWorks()
    {
        _client.DefaultRequestHeaders.Add("X-Anonymous","true");
        var rejected=await SharedPostAsync("/TaiKhoan/DangKy","",new(){["HoTen"]="Test User",["TenStudio"]="Test Studio",["Email"]="short@example.test",["MatKhau"]="123",["XacNhanMatKhau"]="123"});
        Assert.Contains("Mật khẩu từ 12 đến 128 ký tự",WebUtility.HtmlDecode(await rejected.Content.ReadAsStringAsync()));
        using(var scope=_server.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            Assert.False(await db.NguoiDungs.AnyAsync(x=>x.Email=="short@example.test"));
            var user=await db.NguoiDungs.SingleAsync(x=>x.Id==1);
            user.MatKhauMaHoa=new Microsoft.AspNetCore.Identity.PasswordHasher<EventPhotoFinder.Models.NguoiDung>().HashPassword(user,"old");await db.SaveChangesAsync();
        }
        var login=await SharedPostAsync("/TaiKhoan/DangNhap","",new(){["Email"]="a@example.test",["MatKhau"]="old"});
        Assert.Equal(HttpStatusCode.SeeOther,login.StatusCode);
    }

    [Fact]
    public async Task PublicSelfieOver20MbDoesNotReachFaceEngine()
    {
        var path=await PrepareSharedAsync();
        var page=await _client.GetAsync(path);var html=await page.Content.ReadAsStringAsync();
        var csrf=WebUtility.HtmlDecode(System.Text.RegularExpressions.Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        using var form=new MultipartFormDataContent();
        form.Add(new StringContent(csrf),"__RequestVerificationToken");form.Add(new StringContent("true"),"dongY");
        form.Add(new ByteArrayContent(new byte[20*1024*1024+1]),"selfie","large.jpg");
        using var request=new HttpRequestMessage(HttpMethod.Post,path+"/loc"){Content=form};request.Headers.Add("Cookie",SharedCookies(page));
        var response=await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        Assert.Contains("tối đa 20 MB",WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal(0,_server.Services.GetRequiredService<TestFaceEngine>().Calls);
    }
}

public class PublicConfigurationTests
{
    [Theory]
    [InlineData("/Admin/Album")]
    [InlineData("/Photographer/Album")]
    [InlineData("/TaiKhoan/DangNhap")]
    [InlineData("/a/example")]
    public void SensitiveResponsesCannotBeCachedFramedOrIndexed(string path)
    {
        var context=new Microsoft.AspNetCore.Http.DefaultHttpContext();context.Request.Path=path;
        ResponseSecurity.Apply(context);
        Assert.Equal("no-store",context.Response.Headers.CacheControl.ToString());
        Assert.Equal("no-referrer",context.Response.Headers["Referrer-Policy"].ToString());
        Assert.Equal("noindex, nofollow",context.Response.Headers["X-Robots-Tag"].ToString());
        Assert.Equal("SAMEORIGIN",context.Response.Headers["X-Frame-Options"].ToString());
    }
    [Theory]
    [InlineData("http://example.test")]
    [InlineData("https://user:password@example.test")]
    [InlineData("https://example.test/path")]
    [InlineData("https://example.test/?query=1")]
    public void InvalidOriginsCannotBecomeCanonical(string origin)=>Assert.Null(PublicWebsite.Url(origin,"/"));

    [Fact]
    public void ProxyRequiresExplicitTrustAndSupportCannotUseUnsafeUrls()
    {
        Assert.False(new TrustedProxyOptions{Enabled=true}.IsValid());
        Assert.False(new TrustedProxyOptions{Enabled=true,KnownProxies=["not-an-ip"]}.IsValid());
        Assert.True(new TrustedProxyOptions{Enabled=true,KnownProxies=["127.0.0.1","::1"]}.IsValid());
        Assert.False(new WebsiteOptions{SupportUrl="javascript:alert(1)"}.IsValid());
        Assert.False(new WebsiteOptions{PrivacyEmail="bad\nheader@example.test"}.IsValid());
    }
}
