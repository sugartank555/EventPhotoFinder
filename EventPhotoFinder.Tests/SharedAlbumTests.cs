using System.Net;
using System.Text.RegularExpressions;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Photographer;
using EventPhotoFinder.Services.FaceRecognition;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;
namespace EventPhotoFinder.Tests;
public sealed partial class PhotographerTests
{
    [Fact] public async Task PublicPreviewAppearsWhileImportRunsButCannotDownloadUnfinishedOriginal()
    {
        var path=await PrepareSharedAsync();
        using(var scope=_server.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();var photo=await db.HinhAnhs.SingleAsync(p=>p.Id==_photoA);photo.TrangThaiNhapAnh=TrangThaiXuLy.ChoXuLy;photo.DuongDanAnhXemTruoc=null;
            db.CongViecNens.Add(new CongViecNen{AlbumId=_albumA,LoaiCongViec=LoaiCongViec.NhapAnhTuDrive});await db.SaveChangesAsync();
        }
        var html=await _client.GetStringAsync(path);Assert.Contains(path+"/anh/"+_photoA,html);Assert.Contains("data-pending=\"true\"",html);Assert.DoesNotContain("value=\""+_photoA+"\" form=\"download-selected\"",html);
        _server.Services.GetRequiredService<TestRemotePhotos>().Enabled=true;
        Assert.Equal(HttpStatusCode.Redirect,(await _client.GetAsync(path+"/anh/"+_photoA+"?nho=true")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync(path+"/anh/"+_photoA+"?taiVe=true")).StatusCode);
        var progress=await _client.GetStringAsync(path+"/tien-do");Assert.Contains("\"total\":1",progress);Assert.Contains("\"pending\":true",progress);Assert.DoesNotContain("Vector",progress);
    }
    [Fact] public async Task FreshDatabaseAdminIsHashedAndSeedingDoesNotResetExistingAccount()
    {
        var config=_server.Services.GetRequiredService<Microsoft.Extensions.Configuration.IConfiguration>();
        config["AdminSeed:Email"]="new-admin@example.test";config["AdminSeed:Password"]="initial-vps-secret-123";
        await DuLieuKhoiTao.TaoAdminAsync(_server.Services);
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var admin=await db.NguoiDungs.AsNoTracking().SingleAsync(x=>x.VaiTro==VaiTroNguoiDung.QuanTriVien);
        Assert.Equal("new-admin@example.test",admin.Email);Assert.True(admin.DangHoatDong);
        Assert.NotEqual("initial-vps-secret-123",admin.MatKhauMaHoa);
        Assert.NotEqual(PasswordVerificationResult.Failed,new PasswordHasher<NguoiDung>().VerifyHashedPassword(admin,admin.MatKhauMaHoa,"initial-vps-secret-123"));
        config["AdminSeed:Password"]="a-different-secret-456";await DuLieuKhoiTao.TaoAdminAsync(_server.Services);
        Assert.Equal(admin.MatKhauMaHoa,(await db.NguoiDungs.AsNoTracking().SingleAsync(x=>x.Id==admin.Id)).MatKhauMaHoa);
    }
    private async Task<string> PrepareSharedAsync(bool all=true,bool password=false)
    {
        _client.DefaultRequestHeaders.Add("X-Anonymous","true");
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var album=await db.Albums.SingleAsync(a=>a.Id==_albumA);album.ChoPhepXemTatCaAnh=all;
        if(password)album.MatKhauAlbumMaHoa=new PasswordHasher<Album>().HashPassword(album,"album-secret");
        var photo=await db.HinhAnhs.SingleAsync(p=>p.Id==_photoA);photo.TrangThaiNhapAnh=TrangThaiXuLy.HoanThanh;photo.DuongDanAnhNho=$"albums/{album.Id}/thumb.jpg";photo.DuongDanAnhXemTruoc=$"albums/{album.Id}/original.jpg";
        await db.SaveChangesAsync();return new Uri(scope.ServiceProvider.GetRequiredService<ShareLinkService>().GetLink(album)!).AbsolutePath;
    }
    private static string SharedCookies(HttpResponseMessage response)=>response.Headers.TryGetValues("Set-Cookie",out var values)?string.Join("; ",values.Select(v=>v.Split(';')[0])):"";
    private async Task<HttpResponseMessage> SharedGetAsync(string path,string cookie="")
    {using var request=new HttpRequestMessage(HttpMethod.Get,path);if(cookie.Length>0)request.Headers.Add("Cookie",cookie);return await _client.SendAsync(request);}
    private async Task<HttpResponseMessage> SharedPostAsync(string path,string action,Dictionary<string,string>? fields=null,string cookie="",bool selfie=false)
    {
        var page=await SharedGetAsync(path,cookie);var html=await page.Content.ReadAsStringAsync();
        var csrf=WebUtility.HtmlDecode(Regex.Match(html,"name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);Assert.NotEmpty(csrf);
        var allCookies=string.Join("; ",new[]{cookie,SharedCookies(page)}.Where(v=>v.Length>0));
        using var form=new MultipartFormDataContent();form.Add(new StringContent(csrf),"__RequestVerificationToken");
        foreach(var field in fields??new())form.Add(new StringContent(field.Value),field.Key);
        if(selfie)form.Add(new ByteArrayContent(new byte[]{1,2,3}),"selfie","selfie.jpg");
        using var request=new HttpRequestMessage(HttpMethod.Post,path+"/"+action){Content=form};request.Headers.Add("Cookie",allCookies);return await _client.SendAsync(request);
    }
    [Fact] public async Task SharedAlbumIsAnonymousAndRejectsOtherAlbumsAndRevokedLinks()
    {
        var path=await PrepareSharedAsync();var page=await _client.GetAsync(path);var html=WebUtility.HtmlDecode(await page.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK,page.StatusCode);Assert.Contains("Album A",html);Assert.Contains(path+"/anh/"+_photoA,html);Assert.DoesNotContain("studio-sidebar",html);Assert.True(page.Headers.CacheControl!.NoStore);
        _server.Services.GetRequiredService<TestRemotePhotos>().Enabled=true;
        Assert.Equal(HttpStatusCode.Redirect,(await _client.GetAsync(path+"/anh/"+_photoA+"?nho=true")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync(path+"/anh/"+_photoB+"?nho=true")).StatusCode);
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();var album=await db.Albums.SingleAsync(a=>a.Id==_albumA);scope.ServiceProvider.GetRequiredService<ShareLinkService>().Rotate(album);await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync(path+"/anh/"+_photoA+"?nho=true")).StatusCode);
    }
    [Fact] public async Task SharedPasswordProtectsPhotosAndChangingPasswordInvalidatesCookie()
    {
        var path=await PrepareSharedAsync(password:true);var page=await _client.GetStringAsync(path);Assert.Contains("album-password",page);Assert.DoesNotContain("/anh/"+_photoA,page);
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync(path+"/anh/"+_photoA)).StatusCode);
        var wrong=await SharedPostAsync(path,"mo-khoa",new(){["password"]="wrong"});Assert.Contains("Mật khẩu chưa đúng",WebUtility.HtmlDecode(await wrong.Content.ReadAsStringAsync()));
        var opened=await SharedPostAsync(path,"mo-khoa",new(){["password"]="album-secret"});Assert.Equal(HttpStatusCode.Redirect,opened.StatusCode);var cookie=SharedCookies(opened);Assert.Contains("httponly",string.Join(" ",opened.Headers.GetValues("Set-Cookie")).ToLowerInvariant());
        var unlocked=await SharedGetAsync(path,cookie);Assert.Contains("/anh/"+_photoA,await unlocked.Content.ReadAsStringAsync());
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();var album=await db.Albums.SingleAsync(a=>a.Id==_albumA);album.MatKhauAlbumMaHoa=new PasswordHasher<Album>().HashPassword(album,"new-secret");await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,(await SharedGetAsync(path+"/anh/"+_photoA,cookie)).StatusCode);
        Assert.Contains("album-password",await (await SharedGetAsync(path,cookie)).Content.ReadAsStringAsync());
    }
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task FullGalleryCanBeFilteredAndOpeningOriginalLinkClearsFilter(int queryFaceCount)
    {
        var path=await PrepareSharedAsync();
        using(var scope=_server.Services.CreateScope()){
            var index=scope.ServiceProvider.GetRequiredService<FaceIndexService>();await index.QueueAsync(_studioA,_albumA,default);await index.ProcessNextAsync(default);
            var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            db.HinhAnhs.Add(new HinhAnh{AlbumId=_albumA,TenTepGoc="unmatched.jpg",MaTepDrive="unmatched",LoaiTep="image/jpeg",TrangThaiNhapAnh=TrangThaiXuLy.HoanThanh});await db.SaveChangesAsync();
        }
        var all=await _client.GetStringAsync(path);Assert.Contains("unmatched.jpg",all);Assert.Contains("Tất cả ảnh",WebUtility.HtmlDecode(all));
        _server.Services.GetRequiredService<TestFaceEngine>().FaceCount=queryFaceCount;
        var result=await SharedPostAsync(path,"loc",new(){["dongY"]="true"},selfie:true);var cookie=SharedCookies(result);Assert.Equal(HttpStatusCode.Redirect,result.StatusCode);
        var filtered=await (await SharedGetAsync(result.Headers.Location!.ToString(),cookie)).Content.ReadAsStringAsync();Assert.DoesNotContain("unmatched.jpg",filtered);Assert.Contains("Tất cả ảnh",WebUtility.HtmlDecode(filtered));Assert.Contains("Bỏ lọc",WebUtility.HtmlDecode(filtered));
        var reopened=await (await SharedGetAsync(path,cookie)).Content.ReadAsStringAsync();Assert.Contains("unmatched.jpg",reopened);
        var cleared=await (await SharedGetAsync(path+"?all=true",cookie)).Content.ReadAsStringAsync();Assert.Contains("unmatched.jpg",cleared);
    }
    [Fact] public async Task RestrictedSharedAlbumShowsOnlyMatchedPhotosAndRejectsForgedAccess()
    {
        var path=await PrepareSharedAsync(all:false);
        using(var scope=_server.Services.CreateScope()){
            var index=scope.ServiceProvider.GetRequiredService<FaceIndexService>();await index.QueueAsync(_studioA,_albumA,default);await index.ProcessNextAsync(default);
        }
        var html=await _client.GetStringAsync(path);Assert.DoesNotContain(path+"/anh/"+_photoA,html);
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync(path+"/anh/"+_photoA+"?nho=true")).StatusCode);
        var result=await SharedPostAsync(path,"loc",new(){["dongY"]="true"},selfie:true);Assert.Equal(HttpStatusCode.Redirect,result.StatusCode);var cookie=SharedCookies(result);
        var filtered=WebUtility.HtmlDecode(await (await SharedGetAsync(path,cookie)).Content.ReadAsStringAsync());Assert.Contains("1</b>",filtered);Assert.Contains(path+"/anh/"+_photoA,filtered);Assert.DoesNotContain("b.jpg",filtered);Assert.Contains("Bỏ lọc",filtered);
        _server.Services.GetRequiredService<TestRemotePhotos>().Enabled=true;
        Assert.Equal(HttpStatusCode.Redirect,(await SharedGetAsync(path+"/anh/"+_photoA+"?nho=true",cookie)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await SharedGetAsync(path+"/anh/"+_photoB+"?nho=true",cookie)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await SharedGetAsync(path+"/anh/"+_photoA+"?nho=true",cookie+"tampered")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await SharedPostAsync(path,"tai-anh",new(){["hinhAnhIds"]=_photoB.ToString()},cookie)).StatusCode);
        var zip=await SharedPostAsync(path,"tai-anh",new(){["hinhAnhIds"]=_photoA.ToString()},cookie);Assert.Equal(HttpStatusCode.OK,zip.StatusCode);Assert.Equal("application/zip",zip.Content.Headers.ContentType!.MediaType);
        var cleared=await SharedGetAsync(path+"?all=true",cookie);var clearedHtml=WebUtility.HtmlDecode(await cleared.Content.ReadAsStringAsync());Assert.DoesNotContain("Bỏ lọc",clearedHtml);Assert.DoesNotContain(path+"/anh/"+_photoA,clearedHtml);
        Assert.Equal(HttpStatusCode.NotFound,(await SharedGetAsync(path+"/anh/"+_photoA+"?nho=true",SharedCookies(cleared))).StatusCode);
    }
    [Fact] public async Task SharedDownloadPermissionAndExpiryAreEnforced()
    {
        var path=await PrepareSharedAsync();using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();var album=await db.Albums.SingleAsync(a=>a.Id==_albumA);album.ChoPhepTaiAnh=false;await db.SaveChangesAsync();
        var html=await _client.GetStringAsync(path);Assert.DoesNotContain("name=\"hinhAnhIds\"",html);
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync(path+"/anh/"+_photoA+"?taiVe=true")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await SharedPostAsync(path,"tai-anh",new(){["hinhAnhIds"]=_photoA.ToString()})).StatusCode);
        _server.Services.GetRequiredService<TestRemotePhotos>().Enabled=true;Assert.Equal(HttpStatusCode.Redirect,(await _client.GetAsync(path+"/anh/"+_photoA)).StatusCode);
        album.NgayHetHan=DateTime.UtcNow.AddSeconds(-1);await db.SaveChangesAsync();Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync(path)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync(path+"/anh/"+_photoA)).StatusCode);
    }
    [Fact] public async Task SharedFormsRequireCsrfAndPasswordAttemptsAreRateLimited()
    {
        var path=await PrepareSharedAsync(password:true);
        Assert.Equal(HttpStatusCode.BadRequest,(await _client.PostAsync(path+"/mo-khoa",new FormUrlEncodedContent(new Dictionary<string,string>{["password"]="album-secret"}))).StatusCode);
        HttpResponseMessage? last=null;for(var i=0;i<11;i++)last=await SharedPostAsync(path,"mo-khoa",new(){["password"]="wrong"});
        Assert.Equal((HttpStatusCode)429,last!.StatusCode);Assert.Equal(HttpStatusCode.OK,(await _client.GetAsync(path)).StatusCode);
    }
}
