using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Options;
using EventPhotoFinder.Services.Chat;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using OptionsFactory = Microsoft.Extensions.Options.Options;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed class ChatEmailTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private UngDungDbContext db = null!;
    private readonly TestClock clock = new();
    private ChatPresence presence = null!;
    private ChatService chat = null!;
    private readonly ChatEmailOptions settings = new() { Enabled = true, Username = "sender@gmail.com", Password = "test-app-password",
        From = "sender@gmail.com", To = "admin@gmail.com", PublicBaseUrl = "https://cdshot.example" };

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new(new DbContextOptionsBuilder<UngDungDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        db.NguoiDungs.AddRange(new NguoiDung { Id = 1, HoTen = "Thợ ảnh A", Email = "a@example.test" },
            new NguoiDung { Id = 2, HoTen = "Admin", Email = "admin@example.test", VaiTro = VaiTroNguoiDung.QuanTriVien });
        await db.SaveChangesAsync();
        presence = new(clock);
        chat = new(db, presence, OptionsFactory.Create(settings));
    }

    [Fact]
    public async Task OfflineMessageAndItsNotificationAreSavedTogetherAndRetriesDoNotQueueAgain()
    {
        var request = Guid.NewGuid();
        var message = await chat.SendAsync(ChatTests.Principal(1), 1, "Xin hỗ trợ", request, default);
        Assert.True((await db.TinNhanChats.FindAsync(message.Id))!.EmailChoGui);
        var retry = await chat.SendAsync(ChatTests.Principal(1), 1, "Xin hỗ trợ", request, default);
        Assert.Equal(message.Id, retry.Id);
        Assert.Equal(1, await db.TinNhanChats.CountAsync(x => x.EmailChoGui));
        await chat.SendAsync(ChatTests.Principal(2, "QuanTriVien"), 1, "Trả lời", Guid.NewGuid(), default);
        Assert.Equal(1, await db.TinNhanChats.CountAsync(x => x.EmailChoGui));
    }

    [Fact]
    public async Task MultipleTabsAndNavigationGracePreventFalseOfflineButRevokedAdminDoesNotSuppressEmail()
    {
        presence.Connect("tab-a", "2:QuanTriVien:1"); presence.Connect("tab-b", "2:QuanTriVien:1");
        presence.Disconnect("tab-a"); clock.Now = clock.Now.AddSeconds(21);
        await chat.SendAsync(ChatTests.Principal(1), 1, "Admin vẫn mở tab B", Guid.NewGuid(), default);
        Assert.False(await db.TinNhanChats.AnyAsync(x => x.EmailChoGui));
        presence.Disconnect("tab-b");
        await chat.SendAsync(ChatTests.Principal(1), 1, "Đang chuyển trang", Guid.NewGuid(), default);
        Assert.False(await db.TinNhanChats.AnyAsync(x => x.EmailChoGui));
        clock.Now = clock.Now.AddSeconds(21);
        await chat.SendAsync(ChatTests.Principal(1), 1, "Đã offline", Guid.NewGuid(), default);
        Assert.Equal(1, await db.TinNhanChats.CountAsync(x => x.EmailChoGui));
        presence.Connect("stale-admin", "2:QuanTriVien:1");
        (await db.NguoiDungs.FindAsync(2))!.PhienBanXacThuc++; await db.SaveChangesAsync();
        await chat.SendAsync(ChatTests.Principal(1), 1, "Cookie admin đã bị thu hồi", Guid.NewGuid(), default);
        Assert.Equal(2, await db.TinNhanChats.CountAsync(x => x.EmailChoGui));
    }

    [Fact]
    public async Task WorkerBatchesMessagesAndPersistsCooldownForLaterNotifications()
    {
        await chat.SendAsync(ChatTests.Principal(1), 1, "Tin một", Guid.NewGuid(), default);
        await chat.SendAsync(ChatTests.Principal(1), 1, "Tin hai", Guid.NewGuid(), default);
        var fake = new FakeSender();
        Assert.True(await Processor(fake).ProcessNextAsync(default));
        Assert.Equal(2, Assert.Single(fake.Sent).Count);
        db.ChangeTracker.Clear();
        Assert.All(await db.TinNhanChats.ToListAsync(), m => { Assert.False(m.EmailChoGui); Assert.NotNull(m.EmailDaGuiLuc); });
        await chat.SendAsync(ChatTests.Principal(1), 1, "Tin ba", Guid.NewGuid(), default);
        await Processor(fake).ProcessNextAsync(default);
        Assert.Single(fake.Sent);
        db.ChangeTracker.Clear();
        var pending = await db.TinNhanChats.SingleAsync(x => x.EmailChoGui);
        Assert.True(pending.EmailThuLaiLuc > DateTime.UtcNow);
        Assert.Equal(0, pending.EmailSoLanThu);
    }

    [Fact]
    public async Task SmtpFailureDoesNotLoseChatAndCanBeRetriedByNewProcessor()
    {
        await chat.SendAsync(ChatTests.Principal(1), 1, "Tin cần gửi", Guid.NewGuid(), default);
        await Processor(new FakeSender { Fail = true }).ProcessNextAsync(default);
        db.ChangeTracker.Clear();
        var pending = await db.TinNhanChats.SingleAsync();
        Assert.True(pending.EmailChoGui); Assert.Equal(1, pending.EmailSoLanThu);
        Assert.True(pending.EmailThuLaiLuc > DateTime.UtcNow);
        pending.EmailThuLaiLuc = DateTime.UtcNow.AddSeconds(-1); await db.SaveChangesAsync();
        var fake = new FakeSender();
        await Processor(fake).ProcessNextAsync(default);
        Assert.Single(fake.Sent);
        db.ChangeTracker.Clear(); Assert.False((await db.TinNhanChats.SingleAsync()).EmailChoGui);
    }

    [Fact]
    public async Task DisabledEmailDoesNotQueueOrSendAndExhaustedRetriesStop()
    {
        settings.Enabled = false;
        await chat.SendAsync(ChatTests.Principal(1), 1, "Không bật email", Guid.NewGuid(), default);
        Assert.False((await db.TinNhanChats.SingleAsync()).EmailChoGui);
        var fake = new FakeSender();
        Assert.False(await Processor(fake).ProcessNextAsync(default));
        settings.Enabled = true;
        db.TinNhanChats.Add(new() { ThoAnhId = 1, NguoiGuiId = 1, NoiDung = "Hết lượt thử", MaYeuCau = Guid.NewGuid(), EmailChoGui = true, EmailSoLanThu = 10 });
        await db.SaveChangesAsync();
        Assert.False(await Processor(fake).ProcessNextAsync(default));
        Assert.Empty(fake.Sent);
    }

    [Fact]
    public void EmailContainsSenderAndInboxLinkAndConfigRequiresTlsAndValidAddresses()
    {
        Assert.True(settings.IsValid());
        var message = ChatEmailSender.CreateMessage(settings, new(42, "Thợ ảnh A\r\n", "a@example.test", "Nội dung", 2, DateTime.UtcNow));
        Assert.DoesNotContain("\r", message.Subject); Assert.DoesNotContain("\n", message.Subject);
        Assert.Contains("Thợ ảnh A", message.Subject); Assert.Contains("a@example.test", message.TextBody);
        Assert.Contains("https://cdshot.example/Admin/Chat", message.TextBody);
        settings.Password = ""; Assert.False(settings.IsValid());
        settings.Password = "test"; settings.PublicBaseUrl = "http://cdshot.example"; Assert.False(settings.IsValid());
        settings.Enabled = false; Assert.True(settings.IsValid());
    }

    private ChatEmailProcessor Processor(FakeSender sender) => new(db, sender, OptionsFactory.Create(settings), NullLogger<ChatEmailProcessor>.Instance);
    private sealed class FakeSender : IChatEmailSender
    {
        public bool Fail; public List<ChatEmailNotification> Sent { get; } = [];
        public Task SendAsync(ChatEmailNotification message, CancellationToken ct)
        { if (Fail) throw new IOException("SMTP unavailable"); Sent.Add(message); return Task.CompletedTask; }
    }
    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }
    public async Task DisposeAsync() { await db.DisposeAsync(); await connection.DisposeAsync(); }
}
