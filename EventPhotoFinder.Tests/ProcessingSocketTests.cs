using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Fact]
    public async Task ProcessingTableRefreshPreservesFiltersAndReturnsOnlyTableContent()
    {
        long waitingId, completedId;
        using (var scope = _server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            var waiting = new CongViecNen { AlbumId = _albumA };
            var completed = new CongViecNen { AlbumId = _albumA, TrangThai = TrangThaiCongViec.HoanThanh, TienDo = 100 };
            db.AddRange(waiting, completed); await db.SaveChangesAsync();
            waitingId = waiting.Id; completedId = completed.Id;
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, $"/Photographer/CongViec?albumId={_albumA}&trangThai=ChoXuLy");
        request.Headers.Add("X-Processing-Partial", "1");
        var response = await _client.SendAsync(request); response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains($"data-processing-job=\"{waitingId}\"", html);
        Assert.DoesNotContain($"data-processing-job=\"{completedId}\"", html);
        Assert.DoesNotContain("<html", html);
        Assert.DoesNotContain("processing-live.js", html);
    }

    [Fact]
    public async Task ProcessingSocketPushesChangedCountsAndProgressAndStopsForRevokedSession()
    {
        long jobId;
        using (var scope = _server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            var job = new CongViecNen { AlbumId = _albumA, LoaiCongViec = LoaiCongViec.NhapAnhTuDrive };
            db.CongViecNens.Add(job); await db.SaveChangesAsync(); jobId = job.Id;
        }
        using var socket = new ProcessingSocket(await _server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/hubs/processing"), default));
        await socket.Send(new { protocol = "json", version = 1 });
        await socket.Next();
        await socket.Send(new { type = 4, invocationId = "watch", target = "Watch", arguments = new object[] { _albumA, new[] { jobId } } });
        var first = (await socket.Next()).GetProperty("item");
        Assert.Equal(1, first.GetProperty("counts").GetProperty("waiting").GetInt32());
        Assert.Equal(0, first.GetProperty("photos").GetProperty("nhapThanhCong").GetInt32());
        using (var scope = _server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            var job = await db.CongViecNens.SingleAsync(j => j.Id == jobId);
            job.TrangThai = TrangThaiCongViec.DangChay; job.TienDo = 50;
            (await db.HinhAnhs.SingleAsync(p => p.Id == _photoA)).TrangThaiNhapAnh = TrangThaiXuLy.HoanThanh;
            await db.SaveChangesAsync();
        }
        var changed = (await socket.Next()).GetProperty("item");
        Assert.Equal(1, changed.GetProperty("counts").GetProperty("running").GetInt32());
        Assert.Equal(50, changed.GetProperty("jobs")[0].GetProperty("tienDo").GetInt32());
        Assert.Equal(1, changed.GetProperty("photos").GetProperty("nhapThanhCong").GetInt32());
        using (var scope = _server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            (await db.NguoiDungs.SingleAsync(u => u.Id == 1)).PhienBanXacThuc++;
            await db.SaveChangesAsync();
        }
        Assert.True((await socket.Next()).TryGetProperty("error", out _));
    }

    [Fact]
    public async Task ProcessingSocketCannotSubscribeToAnotherStudiosAlbum()
    {
        using var socket = new ProcessingSocket(await _server.CreateWebSocketClient().ConnectAsync(new Uri("ws://localhost/hubs/processing"), default));
        await socket.Send(new { protocol = "json", version = 1 }); await socket.Next();
        await socket.Send(new { type = 4, invocationId = "other", target = "Watch", arguments = new object[] { _albumB, Array.Empty<long>() } });
        var response = await socket.Next();
        Assert.Equal(3, response.GetProperty("type").GetInt32());
        Assert.True(response.TryGetProperty("error", out _));
        Assert.False(response.TryGetProperty("item", out _));
    }

    private sealed class ProcessingSocket(WebSocket socket) : IDisposable
    {
        private string buffered = "";
        public Task Send(object payload) => socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload) + '\u001e')), WebSocketMessageType.Text, true, default);
        public async Task<JsonElement> Next()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
            while (true)
            {
                var split = buffered.IndexOf('\u001e');
                if (split >= 0)
                {
                    var raw = buffered[..split]; buffered = buffered[(split + 1)..];
                    using var json = JsonDocument.Parse(raw);
                    if (json.RootElement.TryGetProperty("type", out var type) && type.GetInt32() == 6) continue;
                    return json.RootElement.Clone();
                }
                var bytes = new byte[16384];
                var read = await socket.ReceiveAsync(new ArraySegment<byte>(bytes), timeout.Token);
                Assert.NotEqual(WebSocketMessageType.Close, read.MessageType);
                buffered += Encoding.UTF8.GetString(bytes, 0, read.Count);
            }
        }
        public void Dispose() { socket.Abort(); socket.Dispose(); }
    }
}
