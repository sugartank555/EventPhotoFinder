using System.Net;
using System.Text.RegularExpressions;
using EventPhotoFinder.Data;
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
    [InlineData(TrangThaiXuLy.ChoXuLy)]
    [InlineData(TrangThaiXuLy.ThatBai)]
    public async Task DetailUsesAvailableThumbnailWhenOriginalHasNotImported(TrangThaiXuLy status)
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>();
        var photo = await db.HinhAnhs.SingleAsync(x => x.Id == _photoA);
        photo.TrangThaiNhapAnh = status;
        photo.DuongDanAnhNho = $"albums/{_albumA}/pending-thumb.jpg";
        photo.DuongDanAnhXemTruoc = null;
        using var bitmap = new SKBitmap(60, 40);
        using (var canvas = new SKCanvas(bitmap)) canvas.Clear(SKColors.Green);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Jpeg, 90);
        await storage.WriteAsync(photo.DuongDanAnhNho, encoded.ToArray(), default);
        await db.SaveChangesAsync();

        var detail = await _client.GetAsync($"/Photographer/HinhAnh/Xem/{_photoA}");
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        Assert.Equal("image/jpeg", detail.Content.Headers.ContentType!.MediaType);
        using var shown = SKBitmap.Decode(await detail.Content.ReadAsByteArrayAsync());
        Assert.Equal(60, shown.Width);
        Assert.Equal(0, _server.Services.GetRequiredService<FakeDrive>().Downloads);
        using var json = System.Text.Json.JsonDocument.Parse(await _client.GetStringAsync($"/Photographer/Album/TienDo/{_albumA}"));
        var item = json.RootElement.GetProperty("anh").EnumerateArray().Single(x => x.GetProperty("id").GetInt32() == _photoA);
        Assert.False(item.GetProperty("gocSanSang").GetBoolean());
        Assert.False(item.GetProperty("chonBia").GetBoolean());
        Assert.Contains("data-original-ready=\"false\"", await _client.GetStringAsync($"/Photographer/Album/ChiTiet/{_albumA}"));

        var album = await db.Albums.SingleAsync(x => x.Id == _albumA);
        album.NgayHetHan = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/Photographer/HinhAnh/Xem/{_photoA}")).StatusCode);
    }

    [Fact]
    public async Task DisplayCopiesAreSmallerCachedAndLeaveOriginalIntact()
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var storage = scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>();
        var display = scope.ServiceProvider.GetRequiredService<DisplayPhotoService>();
        var photo = await db.HinhAnhs.SingleAsync(x => x.Id == _photoA);
        using var bitmap = new SKBitmap(3000, 2000);
        using (var canvas = new SKCanvas(bitmap))
        {
            canvas.Clear(SKColors.LightBlue);
            using var paint = new SKPaint { Color = SKColors.DarkOrange };
            for (var x = 0; x < 3000; x += 20) canvas.DrawCircle(x, 1000, 400, paint);
        }
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Jpeg, 100);
        var original = encoded.ToArray();
        photo.DuongDanAnhNho = $"albums/{_albumA}/legacy-grid-v3.jpg";
        photo.DuongDanAnhXemTruoc = $"albums/{_albumA}/test-original.jpg";
        photo.TrangThaiNhapAnh = TrangThaiXuLy.HoanThanh;
        await storage.WriteAsync(photo.DuongDanAnhNho, original, default);
        await storage.WriteAsync(photo.DuongDanAnhXemTruoc, original, default);
        await db.SaveChangesAsync();

        var grid = await _client.GetAsync($"/Photographer/HinhAnh/Xem/{_photoA}?nho=true");
        var detail = await _client.GetAsync($"/Photographer/HinhAnh/Xem/{_photoA}");
        Assert.Equal(HttpStatusCode.OK, grid.StatusCode);
        Assert.Equal(HttpStatusCode.OK, detail.StatusCode);
        var gridBytes = await grid.Content.ReadAsByteArrayAsync();
        var detailBytes = await detail.Content.ReadAsByteArrayAsync();
        using var gridImage = SKBitmap.Decode(gridBytes);
        using var detailImage = SKBitmap.Decode(detailBytes);
        Assert.Equal(960, gridImage.Width);
        Assert.Equal(1920, detailImage.Width);
        Assert.True(gridBytes.Length < original.Length);
        Assert.True(detailBytes.Length < original.Length);
        Assert.Equal(original, await (await _client.GetAsync($"/Photographer/HinhAnh/Goc/{_photoA}")).Content.ReadAsByteArrayAsync());

        var relative = await display.GetRelativeAsync(photo, true, default);
        var path = storage.Resolve(relative)!;
        var written = File.GetLastWriteTimeUtc(path);
        Assert.Equal(relative, await display.GetRelativeAsync(photo, true, default));
        Assert.Equal(written, File.GetLastWriteTimeUtc(path));
        Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"/Photographer/HinhAnh/Xem/{_photoB}?nho=true")).StatusCode);
    }

    [Fact]
    public async Task ViewerOffersOriginalAndSetsOnlyAnOwnedAlbumPhotoAsCover()
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var photo = await db.HinhAnhs.SingleAsync(x => x.Id == _photoA);
        photo.TrangThaiNhapAnh = TrangThaiXuLy.HoanThanh;
        photo.DuongDanAnhNho = $"albums/{_albumA}/thumb.jpg";
        await db.SaveChangesAsync();
        var html = WebUtility.HtmlDecode(await _client.GetStringAsync($"/Photographer/Album/ChiTiet/{_albumA}"));
        Assert.Contains("id=\"viewer-original\"", html);
        Assert.Contains("id=\"viewer-cover-form\"", html);
        Assert.Contains("Đặt làm ảnh bìa album", html);
        Assert.Matches(new Regex("data-original-url=\"[^\"]*/HinhAnh/Goc/" + _photoA), html);
        Assert.Equal(HttpStatusCode.Redirect, (await PostAsync($"/Photographer/Album/ChonAnhBia/{_albumA}", new() { ["hinhAnhId"] = _photoA.ToString() })).StatusCode);
        Assert.Equal(_photoA, (await db.Albums.AsNoTracking().SingleAsync(x => x.Id == _albumA)).AnhBiaId);
        await PostAsync($"/Photographer/Album/ChonAnhBia/{_albumA}", new() { ["hinhAnhId"] = _photoB.ToString() });
        Assert.Equal(_photoA, (await db.Albums.AsNoTracking().SingleAsync(x => x.Id == _albumA)).AnhBiaId);
    }
}
