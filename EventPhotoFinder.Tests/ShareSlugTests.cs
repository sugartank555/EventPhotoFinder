using System.Net;
using EventPhotoFinder.Data;
using EventPhotoFinder.Services.Photographer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QRCoder;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Fact]
    public async Task CustomShareSlugUpdatesLinkAndQrAndRejectsDuplicatesAndForeignOwners()
    {
        var oldQr = await _client.GetByteArrayAsync($"/Photographer/Album/MaQr/{_albumA}");
        var response = await PostAsync($"/Photographer/Album/LuuDuoiLink/{_albumA}", new() { ["duoiLink"] = " Le-Tot-Nghiep-2026 " });
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        var html = WebUtility.HtmlDecode(await _client.GetStringAsync($"/Photographer/Album/ChiaSe/{_albumA}"));
        Assert.Contains("https://photos.example.test/a/le-tot-nghiep-2026", html);
        Assert.Contains("value=\"le-tot-nghiep-2026\"", html);
        using var data = QRCodeGenerator.GenerateQrCode("https://photos.example.test/a/le-tot-nghiep-2026", QRCodeGenerator.ECCLevel.Q);
        using var qr = new PngByteQRCode(data);
        var actualQr = await _client.GetByteArrayAsync($"/Photographer/Album/MaQr/{_albumA}");
        Assert.Equal(qr.GetGraphic(8), actualQr);
        Assert.False(oldQr.SequenceEqual(actualQr));

        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var other = await db.Albums.SingleAsync(x => x.Id == _albumB);
        other.DuoiLinkChiaSe = "da-duoc-dung";
        await db.SaveChangesAsync();
        var duplicate = await PostAsync($"/Photographer/Album/LuuDuoiLink/{_albumA}", new() { ["duoiLink"] = "DA-DUOC-DUNG" });
        var error = WebUtility.HtmlDecode(await duplicate.Content.ReadAsStringAsync());
        Assert.Contains("Đuôi link này đã được sử dụng", error);
        Assert.Contains("https://photos.example.test/a/le-tot-nghiep-2026", error);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync($"/Photographer/Album/LuuDuoiLink/{_albumB}", new() { ["duoiLink"] = "album-khac" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync($"/Photographer/Album/LuuDuoiLink/{_albumA}", new FormUrlEncodedContent(new Dictionary<string, string> { ["duoiLink"] = "khong-co-csrf" }))).StatusCode);
    }

    [Fact]
    public async Task CustomShareSlugKeepsPasswordAndExpiryAndRevokesPreviousLinks()
    {
        var oldPath = await PrepareSharedAsync(password: true);
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        var before = await db.Albums.AsNoTracking().SingleAsync(x => x.Id == _albumA);
        await service.SetShareSlugAsync(_studioA, _albumA, "su-kien-2026", default);
        var path = "/a/su-kien-2026";
        Assert.Equal(HttpStatusCode.NotFound, (await SharedGetAsync(oldPath)).StatusCode);
        Assert.Contains("album-password", await (await SharedGetAsync(path)).Content.ReadAsStringAsync());
        var unlocked = await SharedPostAsync(path, "mo-khoa", new() { ["password"] = "album-secret" });
        Assert.Equal(HttpStatusCode.Redirect, unlocked.StatusCode);
        var cookie = SharedCookies(unlocked);
        Assert.Contains(path + "/anh/" + _photoA, await (await SharedGetAsync(path, cookie)).Content.ReadAsStringAsync());
        var after = await db.Albums.AsNoTracking().SingleAsync(x => x.Id == _albumA);
        Assert.Equal(before.MatKhauAlbumMaHoa, after.MatKhauAlbumMaHoa);
        Assert.Equal(before.NgayHetHan, after.NgayHetHan);
        Assert.Equal(before.ChoPhepTaiAnh, after.ChoPhepTaiAnh);

        await service.SetShareSlugAsync(_studioA, _albumA, "su-kien-moi", default);
        Assert.Equal(HttpStatusCode.NotFound, (await SharedGetAsync(path, cookie)).StatusCode);
        Assert.Contains("album-password", await (await SharedGetAsync("/a/su-kien-moi", cookie)).Content.ReadAsStringAsync());
        await service.SetShareSlugAsync(_studioA, _albumA, "", default);
        Assert.Equal(HttpStatusCode.NotFound, (await SharedGetAsync("/a/su-kien-moi")).StatusCode);
        var album = await db.Albums.SingleAsync(x => x.Id == _albumA);
        Assert.Null(album.DuoiLinkChiaSe);
        var generated = new Uri(scope.ServiceProvider.GetRequiredService<ShareLinkService>().GetLink(album)!).AbsolutePath;
        Assert.Equal(64, generated.Split('/').Last().Length);
        Assert.Equal(HttpStatusCode.OK, (await SharedGetAsync(generated)).StatusCode);

        await service.SetShareSlugAsync(_studioA, _albumA, "album-het-han", default);
        album.NgayHetHan = DateTime.UtcNow.AddMinutes(-1);
        await db.SaveChangesAsync();
        Assert.Equal(HttpStatusCode.NotFound, (await SharedGetAsync("/a/album-het-han")).StatusCode);
        await Assert.ThrowsAsync<PhotographerException>(() => service.SetShareSlugAsync(_studioA, _albumA, "ten-khac", default));
    }

    [Fact]
    public async Task RotateRevokesCustomSlugAndSavingSameSlugDoesNotChangeTheLink()
    {
        await PrepareSharedAsync();
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        await service.SetShareSlugAsync(_studioA, _albumA, "album-2026", default);
        var original = await db.Albums.AsNoTracking().SingleAsync(x => x.Id == _albumA);
        await service.SetShareSlugAsync(_studioA, _albumA, "ALBUM-2026", default);
        Assert.Equal(original.MaChiaSeMaHoa, (await db.Albums.AsNoTracking().SingleAsync(x => x.Id == _albumA)).MaChiaSeMaHoa);
        await service.RotateAsync(_studioA, _albumA, default);
        Assert.Null((await db.Albums.AsNoTracking().SingleAsync(x => x.Id == _albumA)).DuoiLinkChiaSe);
        Assert.Equal(HttpStatusCode.NotFound, (await SharedGetAsync("/a/album-2026")).StatusCode);
    }

    [Theory]
    [InlineData("ab")]
    [InlineData("-album")]
    [InlineData("album-")]
    [InlineData("ảnh-sự-kiện")]
    [InlineData("album/name")]
    [InlineData("album name")]
    [InlineData("album?x=1")]
    [InlineData("AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA")]
    public async Task InvalidCustomShareSlugLeavesAlbumUnchanged(string slug)
    {
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var service = scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        var before = await db.Albums.AsNoTracking().SingleAsync(x => x.Id == _albumA);
        await Assert.ThrowsAsync<PhotographerException>(() => service.SetShareSlugAsync(_studioA, _albumA, slug, default));
        await Assert.ThrowsAsync<PhotographerException>(() => service.SetShareSlugAsync(_studioA, _albumA, new string('z', 81), default));
        Assert.Equal(before.MaChiaSeMaHoa, (await db.Albums.AsNoTracking().SingleAsync(x => x.Id == _albumA)).MaChiaSeMaHoa);
    }
}
