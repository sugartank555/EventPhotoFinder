using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using EventPhotoFinder.Data;
using EventPhotoFinder.Services.GoogleDrive;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Theory]
    [InlineData(null, "public")]
    [InlineData("DRIVE_ACCESS", "inaccessible")]
    [InlineData("DRIVE_FILE_PERMISSION", "inaccessible")]
    [InlineData("DRIVE_NOT_FOLDER", "invalid")]
    [InlineData("DRIVE_API_KEY", "error")]
    [InlineData("DRIVE_QUOTA", "error")]
    public async Task DriveFolderCheckDistinguishesPublicAccessFromConfigurationErrors(string? error, string expected)
    {
        var drive = new FakeDrive { FolderError = error };
        var result = await DriveFolderCheck.CheckAsync(drive, "https://drive.google.com/drive/folders/folder?resourcekey=shared-key", default);
        Assert.Equal(expected, result.Status);
        Assert.Equal("shared-key", drive.LastResourceKey);
    }

    [Theory]
    [InlineData("https://example.com/private")]
    [InlineData("https://drive.google.com/file/d/photo/view")]
    [InlineData("https://drive.google.com.evil.test/drive/folders/test")]
    public async Task DriveFolderCheckRejectsInvalidLinksWithoutContactingGoogle(string link)
    {
        var drive = new FakeDrive();
        Assert.Equal("invalid", (await DriveFolderCheck.CheckAsync(drive, link, default)).Status);
        Assert.Equal(0, drive.FolderChecks);
    }

    [Fact]
    public async Task CreatingAlbumRechecksAccessAndDoesNotSavePrivateFolder()
    {
        _server.Services.GetRequiredService<FakeDrive>().FolderError = "DRIVE_ACCESS";
        var response = await PostAsync("/Photographer/Album/TaoMoi", new()
        {
            ["TenAlbum"] = "Private album", ["LinkThuMucDrive"] = "https://drive.google.com/drive/folders/private",
            ["NgayDienRa"] = DateTime.UtcNow.ToString("yyyy-MM-dd"),
            ["NgayHetHan"] = DateTime.UtcNow.AddDays(1).ToString("yyyy-MM-dd"),
            ["ChoPhepXemTatCaAnh"] = "true"
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("Bất kỳ ai có đường liên kết", html);
        Assert.Contains("drive-folder-check.js", html);
        Assert.Contains("data-drive-check", html);
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        Assert.False(await db.Albums.AnyAsync(a => a.TenAlbum == "Private album"));
        Assert.Empty(await db.CongViecNens.ToListAsync());
    }

    [Fact]
    public async Task DriveFolderSocketReturnsPublicResultAndRechecksRevokedSession()
    {
        using var socket = await _server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/hubs/drive-folder"), default);
        await SendFrame(new { protocol = "json", version = 1 });
        Assert.Equal("{}", (await ReadFrame()).GetRawText());
        await SendFrame(new { type = 1, invocationId = "1", target = "CheckFolder", arguments = new[] { "https://drive.google.com/drive/folders/test" } });
        var response = await ReadFrame();
        Assert.Equal("public", response.GetProperty("result").GetProperty("status").GetString());
        using (var scope = _server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            (await db.NguoiDungs.SingleAsync(u => u.Id == 1)).PhienBanXacThuc++;
            await db.SaveChangesAsync();
        }
        await SendFrame(new { type = 1, invocationId = "2", target = "CheckFolder", arguments = new[] { "https://drive.google.com/drive/folders/test" } });
        Assert.True((await ReadFrame()).TryGetProperty("error", out _));
        Assert.Equal(1, _server.Services.GetRequiredService<FakeDrive>().FolderChecks);
        socket.Abort();

        async Task SendFrame(object payload) => await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload) + '\u001e')), WebSocketMessageType.Text, true, default);
        async Task<JsonElement> ReadFrame()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var buffer = new byte[16384];
            var text = "";
            while (true)
            {
                var read = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), timeout.Token);
                Assert.NotEqual(WebSocketMessageType.Close, read.MessageType);
                text += Encoding.UTF8.GetString(buffer, 0, read.Count);
                if (!text.Contains('\u001e')) continue;
                foreach (var frame in text.Split('\u001e', StringSplitOptions.RemoveEmptyEntries))
                {
                    using var json = JsonDocument.Parse(frame);
                    if (json.RootElement.TryGetProperty("type", out var type) && type.GetInt32() == 6) continue;
                    return json.RootElement.Clone();
                }
                text = "";
            }
        }
    }
}
