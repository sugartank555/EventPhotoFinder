using System.Net;
using System.Text.RegularExpressions;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.FaceRecognition;
using EventPhotoFinder.Services.Sharing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    private async Task<int[]> SeedMatchingPhotosAsync(int count)
    {
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var photos=Enumerable.Range(0,count).Select(i=>new HinhAnh { AlbumId=_albumA, MaTepDrive=$"many-{i}", TenTepGoc=$"match-{i:D4}.jpg", LoaiTep="image/jpeg", DuongDanAnhNho=$"albums/{_albumA}/many-{i}.jpg", TrangThaiNhapAnh=TrangThaiXuLy.HoanThanh,TrangThaiNhanDien=TrangThaiXuLy.HoanThanh }).ToArray();
        db.HinhAnhs.AddRange(photos);await db.SaveChangesAsync();
        for(var i=0;i<count;i++) {
            var vector=new float[128];vector[0]=.5f+.49f*i/count;vector[1]=MathF.Sqrt(1-vector[0]*vector[0]);
            db.KhuonMatAnhs.Add(new KhuonMatAnh { HinhAnhId=photos[i].Id,VectorKhuonMat=FaceVectors.Encode(vector),SoChieuVector=128,TenModel=FaceVectors.Model,PhienBanModel=FaceVectors.Version,PhienBanQuyTrinh=FaceVectors.Pipeline });
        }
        await db.SaveChangesAsync();return photos.Reverse().Select(p=>p.Id).ToArray();
    }

    private static int[] PrivateResultIds(string html)=>Regex.Matches(html,"<a class=\"photo-open\"[^>]*data-photo-id=\"(\\d+)\"").Select(m=>int.Parse(m.Groups[1].Value)).ToArray();
    private static int[] SharedResultIds(string html)=>Regex.Matches(html,"<a class=\"photo-open\"[^>]*href=\"[^\"]*/anh/(\\d+)").Select(m=>int.Parse(m.Groups[1].Value)).ToArray();

    [Fact]
    public async Task PhotographerResultHasNoHundredPhotoCapAndPagesWithoutReanalyzingSelfie()
    {
        var expected=await SeedMatchingPhotosAsync(125);var security=await AntiforgeryAsync();
        using var form=new MultipartFormDataContent();
        form.Add(new StringContent(security.Token),"__RequestVerificationToken");form.Add(new StringContent(_albumA.ToString()),"albumId");
        form.Add(new StringContent("0.45"),"Nguong");form.Add(new StringContent("true"),"DongY");form.Add(new ByteArrayContent(new byte[]{1,2,3}),"selfie","selfie.jpg");
        using var request=new HttpRequestMessage(HttpMethod.Post,"/Photographer/KhuonMat/Tim"){Content=form};request.Headers.Add("Cookie",security.Cookie);
        var response=await _client.SendAsync(request);Assert.Equal(HttpStatusCode.OK,response.StatusCode);
        var html=WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());Assert.Contains("Tìm thấy 125 ảnh",html);
        Assert.Equal(expected.Take(48),PrivateResultIds(html));
        var key=Regex.Match(html,"ketQua=([A-F0-9]{64})").Groups[1].Value;Assert.NotEmpty(key);
        var second=WebUtility.HtmlDecode(await _client.GetStringAsync($"/Photographer/KhuonMat?albumId={_albumA}&ketQua={key}&trang=2"));
        var third=WebUtility.HtmlDecode(await _client.GetStringAsync($"/Photographer/KhuonMat?albumId={_albumA}&ketQua={key}&trang=3"));
        Assert.Equal(expected.Skip(48).Take(48),PrivateResultIds(second));Assert.Equal(expected.Skip(96),PrivateResultIds(third));
        Assert.Equal(1,_server.Services.GetRequiredService<TestFaceEngine>().Calls);
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync($"/Photographer/KhuonMat?albumId={_albumB}&ketQua={key}&trang=2")).StatusCode);
        var negative=WebUtility.HtmlDecode(await _client.GetStringAsync($"/Photographer/KhuonMat?albumId={_albumA}&ketQua={key}&trang=-5"));Assert.Equal(expected.Take(48),PrivateResultIds(negative));
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var album=await db.Albums.SingleAsync(a=>a.Id==_albumA);album.NgayCapNhat=album.NgayCapNhat.AddSeconds(1);await db.SaveChangesAsync();
        var stale=WebUtility.HtmlDecode(await _client.GetStringAsync($"/Photographer/KhuonMat?albumId={_albumA}&ketQua={key}"));Assert.Contains("Kết quả lọc đã hết hạn hoặc album đã thay đổi",stale);
    }

    [Fact]
    public async Task RestrictedSharedResultsPageBeyondHundredWithSmallCookieAndKeepPermissions()
    {
        var path=await PrepareSharedAsync(all:false);var expected=await SeedMatchingPhotosAsync(125);
        var response=await SharedPostAsync(path,"loc",new(){["dongY"]="true"},selfie:true);
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);var cookie=SharedCookies(response);Assert.InRange(cookie.Length,1,1800);
        var first=WebUtility.HtmlDecode(await (await SharedGetAsync(path+"?filtered=true",cookie)).Content.ReadAsStringAsync());
        var second=WebUtility.HtmlDecode(await (await SharedGetAsync(path+"?filtered=true&page=2",cookie)).Content.ReadAsStringAsync());
        var third=WebUtility.HtmlDecode(await (await SharedGetAsync(path+"?filtered=true&page=3",cookie)).Content.ReadAsStringAsync());
        Assert.Contains("125</b>",first);Assert.Equal(expected.Take(48),SharedResultIds(first));Assert.Equal(expected.Skip(48).Take(48),SharedResultIds(second));Assert.Equal(expected.Skip(96),SharedResultIds(third));
        Assert.Equal(1,_server.Services.GetRequiredService<TestFaceEngine>().Calls);
        _server.Services.GetRequiredService<TestRemotePhotos>().Enabled=true;
        Assert.Equal(HttpStatusCode.Redirect,(await SharedGetAsync(path+"/anh/"+expected[124]+"?nho=true",cookie)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await SharedGetAsync(path+"/anh/"+_photoB+"?nho=true",cookie)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,(await SharedGetAsync(path+"/anh/"+_photoA+"?nho=true",cookie)).StatusCode);
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var album=await db.Albums.SingleAsync(a=>a.Id==_albumA);album.NgayCapNhat=album.NgayCapNhat.AddSeconds(1);await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound,(await SharedGetAsync(path+"/anh/"+expected[124]+"?nho=true",cookie)).StatusCode);
        var stale=WebUtility.HtmlDecode(await (await SharedGetAsync(path+"?filtered=true",cookie)).Content.ReadAsStringAsync());Assert.Contains("Kết quả lọc đã hết hạn hoặc album đã thay đổi",stale);Assert.Empty(SharedResultIds(stale));
    }

    [Fact]
    public async Task SharedCookieStaysSmallWithTenThousandServerSideIds()
    {
        var path=await PrepareSharedAsync(all:false);
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();var access=scope.ServiceProvider.GetRequiredService<SharedAlbumAccess>();
        var album=await db.Albums.AsNoTracking().SingleAsync(a=>a.Id==_albumA);var grant=access.Create(album,Enumerable.Range(1,10000).ToArray(),true);
        var context=new Microsoft.AspNetCore.Http.DefaultHttpContext();access.Write(context,album,path[3..],grant);
        var cookie=context.Response.Headers.SetCookie.ToString().Split(';')[0];Assert.InRange(cookie.Length,1,1800);
        var read=new Microsoft.AspNetCore.Http.DefaultHttpContext();read.Request.Headers.Cookie=cookie;
        var restored=access.Read(read,album);Assert.NotNull(restored);Assert.Equal(10000,restored.PhotoIds.Length);Assert.False(restored.ResultsExpired);
    }
}
