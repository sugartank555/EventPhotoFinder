using System.Net.WebSockets;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using EventPhotoFinder.Data;
using EventPhotoFinder.Hubs;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Chat;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.SignalR;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed class ChatSocketTests
{
    [Fact]
    public async Task WebSocketDeliversInBothDirectionsAndKeepsOtherPhotographerIsolated()
    {
        // Keep the in-memory database alive, but give each request/connection its
        // own SQLite connection. Concurrent hub scopes cannot safely share one.
        var connectionString = $"Data Source=chat-{Guid.NewGuid():N};Mode=Memory;Cache=Shared";
        await using var database = new SqliteConnection(connectionString);
        await database.OpenAsync();
        using var server = new TestServer(new WebHostBuilder().ConfigureServices(services =>
        {
            services.AddDbContext<UngDungDbContext>(o => o.UseSqlite(connectionString));
            services.AddScoped<ChatService>(); services.AddSignalR();
            services.AddScoped<EventPhotoFinder.Services.Photographer.PlanRegistrationService>();
            services.AddSingleton(TimeProvider.System);
            services.AddSingleton<ChatPresence>();
            services.AddOptions<EventPhotoFinder.Options.ChatEmailOptions>();
            services.AddSingleton<IUserIdProvider, ChatUserIdProvider>();
            services.AddControllersWithViews().AddApplicationPart(typeof(ChatHub).Assembly);
            services.AddAuthentication("ChatTest").AddScheme<AuthenticationSchemeOptions, ChatAuthHandler>("ChatTest", _ => { });
            services.AddAuthorization(options =>
            {
                options.AddPolicy("ChiThoAnh", p => p.RequireRole("ThoAnh"));
                options.AddPolicy("ChiQuanTriVien", p => p.RequireRole("QuanTriVien"));
            });
        }).Configure(app =>
        {
            app.UseRouting(); app.UseAuthentication(); app.UseAuthorization();
            app.UseEndpoints(endpoints =>
            {
                endpoints.MapHub<ChatHub>("/hubs/chat");
                endpoints.MapControllerRoute("areas", "{area:exists}/{controller=BangDieuKhien}/{action=Index}/{id?}");
            });
        }));
        using (var scope = server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.NguoiDungs.AddRange(new NguoiDung { Id = 1, HoTen = "A", Email = "a@test.test" },
                new NguoiDung { Id = 2, HoTen = "B", Email = "b@test.test" },
                new NguoiDung { Id = 3, HoTen = "Admin", Email = "admin@test.test", VaiTro = VaiTroNguoiDung.QuanTriVien });
            await db.SaveChangesAsync();
        }
        using var http = server.CreateClient();
        var photographerPage = await http.GetStringAsync("/Photographer/Chat?user=1");
        Assert.Contains("data-admin=\"false\"", photographerPage);
        Assert.Contains("__RequestVerificationToken", photographerPage);
        Assert.Contains("/lib/signalr/signalr.min.js", photographerPage);
        Assert.DoesNotContain("data-admin-chat-presence", photographerPage);
        var adminPage = await http.GetStringAsync("/Admin/Chat?user=3");
        Assert.Contains("data-admin=\"true\"", adminPage);
        Assert.Contains("chat-conversations", adminPage);
        Assert.DoesNotContain("data-admin-chat-presence", adminPage); // The chat page already has its own socket.
        var adminUsersPage = await http.GetStringAsync("/Admin/NguoiDung?user=3");
        Assert.Contains("data-admin-chat-presence", adminUsersPage);
        Assert.Contains("admin-chat-presence.js", adminUsersPage);
        Assert.Equal(System.Net.HttpStatusCode.Forbidden, (await http.GetAsync("/Admin/Chat?user=1")).StatusCode);
        Assert.Equal(System.Net.HttpStatusCode.Unauthorized, (await http.GetAsync("/Photographer/Chat")).StatusCode);
        using var a = await Connect(server, 1);
        using var b = await Connect(server, 2);
        using var admin = await Connect(server, 3);
        await a.Send(new { type = 1, invocationId = "send-a", target = "Send", arguments = new object[] { 1, "Xin chào", Guid.NewGuid() } });
        Assert.Equal("Xin chào", (await a.Message()).GetProperty("noiDung").GetString());
        Assert.False((await a.Completion("send-a")).TryGetProperty("error", out _));
        var incoming = await admin.Message();
        await admin.Send(new { type = 1, invocationId = "reply", target = "Send", arguments = new object[] { 1, "Chào bạn", Guid.NewGuid() } });
        var reply = await a.Message();
        Assert.True(reply.GetProperty("tuQuanTriVien").GetBoolean());
        Assert.Equal("Chào bạn", reply.GetProperty("noiDung").GetString());
        await admin.Message();
        Assert.False((await admin.Completion("reply")).TryGetProperty("error", out _));
        // If B received either private broadcast, it would arrive before this completion.
        await b.Send(new { type = 1, invocationId = "history-b", target = "History", arguments = new object?[] { 2, null } });
        var empty = await b.Completion("history-b");
        Assert.Equal(0, empty.GetProperty("result").GetArrayLength());
        await b.Send(new { type = 1, invocationId = "forbidden", target = "History", arguments = new object?[] { 1, null } });
        Assert.Contains("không có quyền", (await b.Completion("forbidden")).GetProperty("error").GetString());
        using var scope2 = server.Services.CreateScope();
        Assert.Equal(2, await scope2.ServiceProvider.GetRequiredService<UngDungDbContext>().TinNhanChats.CountAsync());
        using var secondAdminTab = await Connect(server, 3);
        await admin.Send(new { type = 1, invocationId = "counts", target = "AdminNotifications", arguments = Array.Empty<object>() });
        Assert.Equal(1, (await admin.Completion("counts")).GetProperty("result").GetProperty("unreadMessages").GetInt64());
        await admin.Send(new { type = 1, invocationId = "read", target = "ReadConversation", arguments = new object[] { 1, incoming.GetProperty("id").GetInt64() } });
        Assert.Equal("AdminNotificationsChanged", (await admin.Next()).GetProperty("target").GetString());
        Assert.Equal("AdminNotificationsChanged", (await secondAdminTab.Next()).GetProperty("target").GetString());
        Assert.False((await admin.Completion("read")).TryGetProperty("error", out _));
        await secondAdminTab.Send(new { type = 1, invocationId = "tab-counts", target = "AdminNotifications", arguments = Array.Empty<object>() });
        Assert.Equal(0, (await secondAdminTab.Completion("tab-counts")).GetProperty("result").GetProperty("unreadMessages").GetInt64());
        await b.Send(new { type = 1, invocationId = "private-counts", target = "AdminNotifications", arguments = Array.Empty<object>() });
        Assert.True((await b.Completion("private-counts")).TryGetProperty("error", out _));
        using (var orderScope = server.Services.CreateScope())
        {
            var db = orderScope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            var studio = new Studio { NguoiDungId = 1, TenStudio = "A" };
            var plan = new GoiDichVu { TenGoi = "Socket order", SoNgayHieuLuc = 365 };
            db.AddRange(studio, plan); await db.SaveChangesAsync();
            await orderScope.ServiceProvider.GetRequiredService<EventPhotoFinder.Services.Photographer.PlanRegistrationService>()
                .CreateAsync(ChatTests.Principal(1), studio.Id, plan.Id, CachApDungGoi.SauGoiHienTai, null, default);
        }
        Assert.Contains("Yêu cầu đăng ký", (await admin.Message()).GetProperty("noiDung").GetString());
        await secondAdminTab.Message(); await a.Message();
        await admin.Send(new { type = 1, invocationId = "order-counts", target = "AdminNotifications", arguments = Array.Empty<object>() });
        Assert.Equal(1, (await admin.Completion("order-counts")).GetProperty("result").GetProperty("newRegistrations").GetInt32());
    }

    private static async Task<SocketFrames> Connect(TestServer server, int user)
    {
        var socket = await server.CreateWebSocketClient().ConnectAsync(new Uri($"ws://localhost/hubs/chat?user={user}"), default);
        var frames = new SocketFrames(socket);
        await frames.Send(new { protocol = "json", version = 1 });
        Assert.Equal("{}", (await frames.Next()).GetRawText());
        return frames;
    }

    private sealed class SocketFrames(WebSocket socket) : IDisposable
    {
        private string buffered = "";
        public Task Send(object payload) => socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(payload) + '\u001e')), WebSocketMessageType.Text, true, CancellationToken.None);
        public async Task<JsonElement> Message()
        {
            var frame = await Next();
            Assert.True(frame.TryGetProperty("target", out var target) && target.GetString() == "MessageReceived",
                $"Expected MessageReceived, got: {frame.GetRawText()}");
            return frame.GetProperty("arguments")[0];
        }
        public async Task<JsonElement> Completion(string invocationId)
        {
            var frame = await Next();
            Assert.True(frame.TryGetProperty("invocationId", out var id) && id.GetString() == invocationId,
                $"Expected completion for {invocationId}, got: {frame.GetRawText()}");
            return frame;
        }
        public async Task<JsonElement> Next()
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            while (true)
            {
                var split = buffered.IndexOf('\u001e');
                if (split >= 0)
                {
                    var raw = buffered[..split]; buffered = buffered[(split + 1)..];
                    using var json = JsonDocument.Parse(raw);
                    var frame = json.RootElement.Clone();
                    if (frame.TryGetProperty("type", out var type) && type.GetInt32() == 6) continue;
                    return frame;
                }
                var bytes = new byte[16384];
                var read = await socket.ReceiveAsync(new ArraySegment<byte>(bytes), timeout.Token);
                Assert.NotEqual(WebSocketMessageType.Close, read.MessageType);
                buffered += Encoding.UTF8.GetString(bytes, 0, read.Count);
            }
        }
        public void Dispose() { socket.Abort(); socket.Dispose(); }
    }

    private sealed class ChatAuthHandler(IOptionsMonitor<AuthenticationSchemeOptions> options, ILoggerFactory logger, UrlEncoder encoder)
        : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
    {
        protected override Task<AuthenticateResult> HandleAuthenticateAsync()
        {
            if (!int.TryParse(Request.Query["user"], out var user)) return Task.FromResult(AuthenticateResult.NoResult());
            return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(ChatTests.Principal(user, user == 3 ? "QuanTriVien" : "ThoAnh"), "ChatTest")));
        }
    }
}
