using System.Net;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.GoogleDrive;
using EventPhotoFinder.Services.Photographer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Theory]
    [InlineData(8)]
    [InlineData(120)]
    public async Task ImportResumesAfterTransientFailureWithoutDuplicatePhotosOrDownloads(int count)
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var plan = await db.GoiDichVus.SingleAsync(); plan.SoAnhToiDaMoiAlbum = 200;
        var fake = new PagedDrive(count);
        var storage = new DrivePreviewStorage(scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>(), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions()));
        var importer = new DriveImportService(db,fake,storage,scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>());
        db.CongViecNens.Add(new CongViecNen { AlbumId=_albumA }); await db.SaveChangesAsync();
        await importer.ProcessNextAsync(default);
        Assert.Equal(3, await db.HinhAnhs.CountAsync(p=>p.AlbumId==_albumA && p.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh));
        var job = await db.CongViecNens.SingleAsync(); Assert.Equal(TrangThaiCongViec.ChoXuLy,job.TrangThai);
        // Emulate recovery of an expired lease after a restart, preserving committed per-photo results.
        job.TrangThai=TrangThaiCongViec.DangChay; job.ThoiDiemHetHanKhoa=DateTime.UtcNow.AddMinutes(-1); await db.SaveChangesAsync();
        await importer.ProcessNextAsync(default);
        Assert.Equal(count,await db.HinhAnhs.CountAsync(p=>p.AlbumId==_albumA && p.MaTepDrive.StartsWith("paged-")));
        Assert.Equal(count,await db.HinhAnhs.CountAsync(p=>p.AlbumId==_albumA && p.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh));
        Assert.Equal(count+1,fake.Attempts); Assert.Equal(count,fake.Thumbnails);
        db.CongViecNens.Add(new CongViecNen { AlbumId=_albumA,LoaiCongViec=LoaiCongViec.DongBoDrive }); await db.SaveChangesAsync();
        await importer.ProcessNextAsync(default);
        Assert.Equal(count+1,fake.Attempts); Assert.Equal(count,fake.Thumbnails);
        using var json=System.Text.Json.JsonDocument.Parse(await _client.GetStringAsync($"/Photographer/Album/TienDo/{_albumA}"));
        Assert.InRange(json.RootElement.GetProperty("anh").GetArrayLength(),1,48);
        Assert.Equal(count,json.RootElement.GetProperty("nhapThanhCong").GetInt32());
    }

    private sealed class PagedDrive(int count) : IGoogleDriveClient
    {
        public int Attempts; public int Thumbnails;
        public Task CheckFolderAsync(string id,string? key,CancellationToken ct)=>Task.CompletedTask;
        public Task<DrivePage> ListAsync(string id,string? key,string? token,CancellationToken ct) {
            var start=token==null?0:int.Parse(token); var end=Math.Min(start+24,count);
            return Task.FromResult(new DrivePage(Enumerable.Range(start,end-start).Select(i=>new DriveImage($"paged-{i}",$"{i}.jpg","image/jpeg",100,null,"v1","hash",null,true)).ToArray(),end<count?end.ToString():null));
        }
        public Task<byte[]?> DownloadThumbnailAsync(DriveImage file,CancellationToken ct){Thumbnails++;return Task.FromResult<byte[]?>(Image());}
        public Task<byte[]> DownloadAsync(DriveImage file,CancellationToken ct){if(++Attempts==4)throw new DriveException("NETWORK","Temporary test failure",true);return Task.FromResult(Image());}
        private static byte[] Image(){using var image=new SKBitmap(30,20);image.Erase(SKColors.Green);using var data=image.Encode(SKEncodedImageFormat.Jpeg,90);return data.ToArray();}
    }

    [Fact]
    public async Task ImportedVariantsAreReadyWithoutRenderingAndOriginalBytesStayIntact()
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>();
        var previews = new DrivePreviewStorage(storage, Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions()));
        using var bitmap = new SKBitmap(3000, 2000); bitmap.Erase(SKColors.Orange);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Png, 100);
        var bytes = encoded.ToArray();
        var saved = await previews.SaveAsync(_albumA, bytes, default);
        var photo = await db.HinhAnhs.SingleAsync(p => p.Id == _photoA);
        photo.DuongDanAnhNho = saved.Thumbnail; photo.DuongDanAnhXemTruoc = saved.Preview;
        photo.TrangThaiNhapAnh = TrangThaiXuLy.HoanThanh; await db.SaveChangesAsync();
        var display = scope.ServiceProvider.GetRequiredService<DisplayPhotoService>();
        Assert.Equal(saved.Thumbnail, await display.GetRelativeAsync(photo, true, default));
        Assert.Equal(DrivePreviewStorage.DetailPath(saved.Preview), await display.GetRelativeAsync(photo, false, default));
        using var detail = SKBitmap.Decode(storage.Resolve(DrivePreviewStorage.DetailPath(saved.Preview))!);
        Assert.Equal(1920, detail.Width);
        Assert.Equal(bytes, await File.ReadAllBytesAsync(storage.Resolve(saved.Preview)!));
        Assert.False(Directory.Exists(storage.Resolve($"albums/{_albumA}/display")));
        Assert.Equal(0, _server.Services.GetRequiredService<FakeDrive>().Downloads);
    }

    [Fact]
    public async Task PublicLightboxUsesDisplayCopyAndDownloadStillUsesOriginal()
    {
        var path = await PrepareSharedAsync();
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>();
        using var bitmap = new SKBitmap(3000, 2000); bitmap.Erase(SKColors.Purple);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Jpeg, 100);
        var bytes = encoded.ToArray();
        var saved = await new DrivePreviewStorage(storage, Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions())).SaveAsync(_albumA, bytes, default);
        var photo = await db.HinhAnhs.SingleAsync(p => p.Id == _photoA);
        photo.DuongDanAnhNho = saved.Thumbnail; photo.DuongDanAnhXemTruoc = saved.Preview; await db.SaveChangesAsync();
        var response = await _client.GetAsync(path + "/anh/" + _photoA);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        using var detail = SKBitmap.Decode(await response.Content.ReadAsByteArrayAsync()); Assert.Equal(1920, detail.Width);
        Assert.Equal(bytes, await (await _client.GetAsync(path + "/anh/" + _photoA + "?taiVe=true")).Content.ReadAsByteArrayAsync());
        Assert.Equal(0, _server.Services.GetRequiredService<FakeDrive>().Downloads);
    }

    [Fact]
    public async Task DisplayUpgradeDoesNotInvalidateUnchangedFaceVectors()
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var storage = new DrivePreviewStorage(scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>(), Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions()));
        var fake = new FakeDrive { Thumbnails = true };
        var importer = new DriveImportService(db, fake, storage, scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>());
        db.CongViecNens.Add(new CongViecNen { AlbumId = _albumA }); await db.SaveChangesAsync(); await importer.ProcessNextAsync(default);
        var photo = await db.HinhAnhs.SingleAsync(p => p.MaTepDrive == "real-file");
        var originalPath = photo.DuongDanAnhXemTruoc;
        photo.DuongDanAnhNho = null; photo.TrangThaiNhanDien = TrangThaiXuLy.HoanThanh; photo.SoKhuonMat = 1;
        db.KhuonMatAnhs.Add(new KhuonMatAnh { HinhAnhId = photo.Id, VectorKhuonMat = new byte[512] });
        db.CongViecNens.Add(new CongViecNen { AlbumId = _albumA, LoaiCongViec = LoaiCongViec.DongBoDrive }); await db.SaveChangesAsync();
        await importer.ProcessNextAsync(default);
        Assert.Equal(1, fake.Downloads);
        Assert.True((await db.KhuonMatAnhs.AsNoTracking().SingleAsync()).ConHieuLuc);
        var updated = await db.HinhAnhs.AsNoTracking().SingleAsync(p => p.Id == photo.Id);
        Assert.Equal(originalPath, updated.DuongDanAnhXemTruoc);
        Assert.Equal(TrangThaiXuLy.HoanThanh, updated.TrangThaiNhanDien); Assert.Equal(1, updated.SoKhuonMat);
    }
}

public sealed class PhotoWorkLimiterTests
{
    [Fact]
    public async Task QueueIsBoundedAndCancellationReleasesAdmission()
    {
        var limiter = new PhotoWorkLimiter(Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions { ImageConcurrency = 1, ImageQueueCapacity = 2 }));
        using var first = await limiter.EnterAsync("photo", default);
        using var cancel = new CancellationTokenSource();
        var second = limiter.EnterAsync("photo", cancel.Token);
        var busy = await Assert.ThrowsAsync<DriveException>(() => limiter.EnterAsync("third", default)); Assert.True(busy.Transient);
        cancel.Cancel(); await Assert.ThrowsAnyAsync<OperationCanceledException>(() => second);
        first.Dispose(); using var next = await limiter.EnterAsync("photo", default);
    }
}
