using System.Net;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.FaceRecognition;
using EventPhotoFinder.Services.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Fact]
    public async Task ForgetRevokesStoredResultsAndOldCookieWithoutUnlockingPassword()
    {
        var path=await PrepareSharedAsync(all:false,password:true);
        var unlocked=await SharedPostAsync(path,"mo-khoa",new(){["password"]="album-secret"});
        var unlockCookie=SharedCookies(unlocked);
        using(var scope=_server.Services.CreateScope()){
            var index=scope.ServiceProvider.GetRequiredService<FaceIndexService>();
            await index.QueueAsync(_studioA,_albumA,default);await index.ProcessNextAsync(default);
        }
        var found=await SharedPostAsync(path,"loc",new(){["dongY"]="true"},unlockCookie,selfie:true);
        Assert.Equal(HttpStatusCode.Redirect,found.StatusCode);
        var cookie=SharedCookies(found);
        Assert.Contains("Xóa kết quả tìm kiếm",WebUtility.HtmlDecode(await (await SharedGetAsync(path,cookie)).Content.ReadAsStringAsync()));
        Assert.Equal(HttpStatusCode.BadRequest,(await _client.PostAsync(path+"/xoa-ket-qua",new StringContent(""))).StatusCode);
        _server.Services.GetRequiredService<TestRemotePhotos>().Enabled=true;
        Assert.Equal(HttpStatusCode.Redirect,(await SharedGetAsync(path+"/anh/"+_photoA+"?nho=true",cookie)).StatusCode);
        var forgotten=await SharedPostAsync(path,"xoa-ket-qua",cookie:cookie);
        Assert.Equal(HttpStatusCode.Redirect,forgotten.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await SharedGetAsync(path+"/anh/"+_photoA+"?nho=true",cookie)).StatusCode);
        var html=await (await SharedGetAsync(path,SharedCookies(forgotten))).Content.ReadAsStringAsync();
        Assert.DoesNotContain("album-password",html);
        Assert.DoesNotContain(path+"/anh/"+_photoA,html);
        Assert.Contains("album-password",await _client.GetStringAsync(path));
    }

    [Fact]
    public async Task ReplacingResultRevokesOnlyThisAlbumsPreviousSnapshot()
    {
        var path=await PrepareSharedAsync(all:false);
        using var scope=_server.Services.CreateScope();
        var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var album=await db.Albums.AsNoTracking().SingleAsync(a=>a.Id==_albumA);
        var access=scope.ServiceProvider.GetRequiredService<SharedAlbumAccess>();
        var first=new Microsoft.AspNetCore.Http.DefaultHttpContext();
        access.Write(first,album,path.Split('/').Last(),access.Create(album,new[]{_photoA},true));
        var context=new Microsoft.AspNetCore.Http.DefaultHttpContext();
        context.Request.Headers.Cookie=first.Response.Headers.SetCookie.ToString().Split(';')[0];
        var previous=access.Read(context,album)!;
        var store=scope.ServiceProvider.GetRequiredService<PhotoResultStore>();
        var other=store.Save(new object(),DateTime.UtcNow.AddHours(1),0);
        access.Write(context,album,path.Split('/').Last(),access.Create(album,new[]{_photoA},true));
        Assert.Null(store.Read<AlbumAccess>(previous.ResultId));
        Assert.NotNull(store.Read<object>(other));
    }

    [Fact]
    public async Task DashboardProcessingCountsAndLinksAreScopedToCurrentStudio()
    {
        using(var scope=_server.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            db.CongViecNens.AddRange(
                new(){AlbumId=_albumA,TrangThai=TrangThaiCongViec.ChoXuLy},
                new(){AlbumId=_albumA,TrangThai=TrangThaiCongViec.DangChay},
                new(){AlbumId=_albumA,TrangThai=TrangThaiCongViec.ThatBai},
                new(){AlbumId=_albumB,TrangThai=TrangThaiCongViec.ChoXuLy});
            await db.SaveChangesAsync();
        }
        var html=WebUtility.HtmlDecode(await _client.GetStringAsync("/Photographer/BangDieuKhien"));
        Assert.Contains("1 tác vụ chờ xử lý · 1 tác vụ đang chạy · 1 tác vụ lỗi",html);
        Assert.Contains("trangThai=ChoXuLy",html);
        Assert.Contains("trangThai=ThatBai",html);
    }

    [Fact]
    public async Task SharedAlbumExplainsUnpreparedIndexAndLinksToPrivacyWithoutAlbumToken()
    {
        var path=await PrepareSharedAsync(all:false);
        var html=WebUtility.HtmlDecode(await _client.GetStringAsync(path));
        Assert.Contains("Album chưa có dữ liệu khuôn mặt sẵn sàng",html);
        Assert.Contains("href=\"/Home/Privacy\"",html);
        Assert.Contains("Tôi đồng ý xử lý khuôn mặt",html);
        var privacy=WebUtility.HtmlDecode(await _client.GetStringAsync("/Home/Privacy"));
        Assert.Contains("Quyền riêng tư và dữ liệu ảnh",privacy);
        Assert.DoesNotContain("Use this page",privacy);
    }

    [Fact]
    public async Task LoginAttemptsAreRateLimitedWithRetryGuidanceAndGetRemainsAvailable()
    {
        _client.DefaultRequestHeaders.Add("X-Anonymous","true");
        HttpResponseMessage? last=null;
        for(var i=0;i<11;i++)last=await SharedPostAsync("/TaiKhoan/DangNhap","",new(){["Email"]="unknown@example.test",["MatKhau"]="wrong"});
        Assert.Equal((HttpStatusCode)429,last!.StatusCode);
        Assert.NotNull(last.Headers.RetryAfter);
        Assert.Contains("một phút",System.Text.Json.JsonDocument.Parse(await last.Content.ReadAsStringAsync()).RootElement.GetProperty("errors")[0].GetString());
        Assert.Equal(HttpStatusCode.OK,(await _client.GetAsync("/TaiKhoan/DangNhap")).StatusCode);
    }
}
