using System.Net;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Photographer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Fact]
    public async Task DeletedAlbumDisappearsAndCleanupRemovesOnlyItsObjectsIncludingOrphans()
    {
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var service=scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();var storage=scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>();
        var remote=_server.Services.GetRequiredService<TestRemotePhotos>();remote.Enabled=true;
        foreach(var name in new[]{"originals/original.jpg","display/detail.jpg","thumb.jpg","orphan.tmp"})await storage.WriteAsync($"albums/{_albumA}/{name}",new byte[]{1,2,3},default);
        await storage.WriteAsync($"albums/{_albumB}/keep.jpg",new byte[]{4},default);
        db.KhuonMatAnhs.Add(new KhuonMatAnh{HinhAnhId=_photoA,VectorKhuonMat=new byte[512]});
        db.CongViecNens.Add(new CongViecNen{AlbumId=_albumA,HinhAnhId=_photoA});await db.SaveChangesAsync();
        await service.DeleteAsync(_studioA,_albumA,default);
        var listing=await _client.GetStringAsync("/Photographer/Album");Assert.DoesNotContain("Album A",listing);
        Assert.DoesNotContain("Album A",await _client.GetStringAsync("/Photographer/BangDieuKhien"));
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync($"/Photographer/Album/ChiTiet/{_albumA}")).StatusCode);
        var cleanup=new AlbumCleanupService(db,storage,NullLogger<AlbumCleanupService>.Instance);
        Assert.True(await cleanup.ProcessNextAsync(default));
        Assert.DoesNotContain(remote.Objects.Keys,k=>k.StartsWith($"albums/{_albumA}/"));Assert.Contains($"albums/{_albumB}/keep.jpg",remote.Objects.Keys);
        Assert.False(Directory.Exists(storage.Resolve($"albums/{_albumA}")));Assert.True(File.Exists(storage.Resolve($"albums/{_albumB}/keep.jpg")));
        Assert.False(await db.HinhAnhs.AnyAsync(p=>p.AlbumId==_albumA));Assert.Empty(await db.KhuonMatAnhs.ToListAsync());
        Assert.False(await db.CongViecNens.AnyAsync(j=>j.AlbumId==_albumA && j.HinhAnhId!=null));
        Assert.True(await db.Albums.AnyAsync(a=>a.Id==_albumA));Assert.Equal(2,await service.MonthlyCountAsync(_studioA,default)+await service.MonthlyCountAsync(_studioB,default));
        await Assert.ThrowsAsync<IOException>(()=>storage.WriteAsync($"albums/{_albumA}/late.jpg",new byte[]{5},default));
        // Simulate an upload already on the wire before revocation, then recovery of the final sweep.
        remote.Objects[$"albums/{_albumA}/late.jpg"]=new byte[]{5};
        var job=await db.CongViecNens.SingleAsync(j=>j.LoaiCongViec==LoaiCongViec.DonDepAlbum);Assert.Equal(50,job.TienDo);
        job.LanThuTiepTheo=DateTime.UtcNow.AddSeconds(-1);await db.SaveChangesAsync();await cleanup.ProcessNextAsync(default);
        Assert.DoesNotContain(remote.Objects.Keys,k=>k.StartsWith($"albums/{_albumA}/"));
        Assert.Equal(TrangThaiCongViec.HoanThanh,(await db.CongViecNens.AsNoTracking().SingleAsync(j=>j.Id==job.Id)).TrangThai);
    }

    [Fact]
    public async Task CleanupFailureKeepsDataAndRetriesWithoutReportingCompletion()
    {
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var storage=scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>();var remote=_server.Services.GetRequiredService<TestRemotePhotos>();remote.Enabled=true;remote.FailCleanup=true;
        await scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>().DeleteAsync(_studioA,_albumA,default);
        await new AlbumCleanupService(db,storage,NullLogger<AlbumCleanupService>.Instance).ProcessNextAsync(default);
        var job=await db.CongViecNens.AsNoTracking().SingleAsync(j=>j.LoaiCongViec==LoaiCongViec.DonDepAlbum);
        Assert.Equal(TrangThaiCongViec.ChoXuLy,job.TrangThai);Assert.NotNull(job.NoiDungLoi);Assert.NotNull(job.LanThuTiepTheo);
        Assert.True(await db.HinhAnhs.AnyAsync(p=>p.AlbumId==_albumA));
    }
}
