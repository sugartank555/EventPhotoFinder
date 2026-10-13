using System.Net;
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
    [Fact]
    public async Task BulkRetryCoversAllPagesPreservesAttemptsAndSkipsBusyOrSuccessfulPhotos()
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        var failed = Enumerable.Range(0,30).Select(i=>new HinhAnh { AlbumId=_albumA, MaTepDrive=$"bulk-{i}", TenTepGoc=$"{i}.jpg", LoaiTep="image/jpeg", TrangThaiNhapAnh=TrangThaiXuLy.ThatBai }).ToList();
        var success = new HinhAnh { AlbumId=_albumA, MaTepDrive="success", TenTepGoc="success.jpg", LoaiTep="image/jpeg", TrangThaiNhapAnh=TrangThaiXuLy.HoanThanh, TrangThaiNhanDien=TrangThaiXuLy.HoanThanh };
        var faceError = new HinhAnh { AlbumId=_albumA, MaTepDrive="face-error", TenTepGoc="face.jpg", LoaiTep="image/jpeg", TrangThaiNhapAnh=TrangThaiXuLy.HoanThanh, TrangThaiNhanDien=TrangThaiXuLy.ThatBai };
        db.HinhAnhs.AddRange(failed); db.AddRange(success,faceError); await db.SaveChangesAsync();
        var existing = new CongViecNen { AlbumId=_albumA,HinhAnhId=_photoA,LoaiCongViec=LoaiCongViec.NhapAnhTuDrive,TrangThai=TrangThaiCongViec.ThatBai,SoLanThu=2 };
        var exhausted = new CongViecNen { AlbumId=_albumA,HinhAnhId=failed[1].Id,LoaiCongViec=LoaiCongViec.NhapAnhTuDrive,TrangThai=TrangThaiCongViec.ThatBai,SoLanThu=3 };
        db.AddRange(existing,exhausted,new CongViecNen { AlbumId=_albumA,HinhAnhId=failed[0].Id,LoaiCongViec=LoaiCongViec.NhapAnhTuDrive });
        db.KhuonMatAnhs.Add(new KhuonMatAnh { HinhAnhId=success.Id,VectorKhuonMat=new byte[512] }); await db.SaveChangesAsync();

        var result = await service.RetryAllFailedPhotosAsync(_studioA,_albumA,default);
        Assert.Equal(30,result.Queued); Assert.Equal(2,result.Skipped);
        Assert.Equal(2,existing.SoLanThu); Assert.Equal(TrangThaiCongViec.ChoXuLy,existing.TrangThai);
        Assert.Equal(3,exhausted.SoLanThu); Assert.Equal(TrangThaiCongViec.ThatBai,exhausted.TrangThai);
        Assert.Equal(LoaiCongViec.XuLyKhuonMat,(await db.CongViecNens.SingleAsync(j=>j.HinhAnhId==faceError.Id)).LoaiCongViec);
        Assert.False(await db.CongViecNens.AnyAsync(j=>j.HinhAnhId==success.Id || j.AlbumId==_albumB));
        Assert.True((await db.KhuonMatAnhs.SingleAsync()).ConHieuLuc);
        var count=await db.CongViecNens.CountAsync();
        var repeat=await service.RetryAllFailedPhotosAsync(_studioA,_albumA,default);
        Assert.Equal(0,repeat.Queued); Assert.Equal(32,repeat.Skipped); Assert.Equal(count,await db.CongViecNens.CountAsync());
    }

    [Fact]
    public async Task BulkRetryRequiresOwnershipAndAntiforgeryAndShowsProgress()
    {
        Assert.Equal(HttpStatusCode.NotFound,(await PostAsync("/Photographer/HinhAnh/ThuLaiTatCa",new(){["albumId"]=_albumB.ToString()})).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,(await _client.PostAsync("/Photographer/HinhAnh/ThuLaiTatCa",new FormUrlEncodedContent(new Dictionary<string,string>{["albumId"]=_albumA.ToString()}))).StatusCode);
        var html=WebUtility.HtmlDecode(await _client.GetStringAsync($"/Photographer/HinhAnh?albumId={_albumA}&chiLoi=true"));
        Assert.Contains("Xử lý lại toàn bộ ảnh lỗi",html);
        var response=await PostAsync("/Photographer/HinhAnh/ThuLaiTatCa",new(){["albumId"]=_albumA.ToString()});
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode); Assert.Contains($"/Album/ChiTiet/{_albumA}",response.Headers.Location!.ToString());
    }

    [Fact]
    public async Task BulkRetryDoesNotQueueDuringAlbumJobOrAfterExpiry()
    {
        using var scope = _server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();var service=scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        db.CongViecNens.Add(new CongViecNen{AlbumId=_albumA});await db.SaveChangesAsync();
        await Assert.ThrowsAsync<PhotographerException>(()=>service.RetryAllFailedPhotosAsync(_studioA,_albumA,default));
        Assert.Equal(1,await db.CongViecNens.CountAsync());
        var album=await db.Albums.SingleAsync(a=>a.Id==_albumA);album.NgayHetHan=DateTime.UtcNow.AddDays(-1);await db.SaveChangesAsync();
        await Assert.ThrowsAsync<PhotographerException>(()=>service.RetryAllFailedPhotosAsync(_studioA,_albumA,default));
        Assert.Equal(1,await db.CongViecNens.CountAsync());
    }
}
