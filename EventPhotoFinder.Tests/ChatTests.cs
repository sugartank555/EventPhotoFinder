using System.Security.Claims;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Chat;
using Microsoft.AspNetCore.SignalR;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class ChatTests : IAsyncLifetime
{
    private readonly SqliteConnection connection = new("Data Source=:memory:");
    private UngDungDbContext db = null!;
    private ChatService chat = null!;
    internal static ClaimsPrincipal Principal(int id, string role = "ThoAnh", int version = 1) => new(new ClaimsIdentity([
        new(ClaimTypes.NameIdentifier, id.ToString()), new(ClaimTypes.Role, role), new("AuthVersion", version.ToString())], "Test"));

    public async Task InitializeAsync()
    {
        await connection.OpenAsync();
        db = new(new DbContextOptionsBuilder<UngDungDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        db.NguoiDungs.AddRange(
            new NguoiDung { Id = 1, HoTen = "Thợ ảnh A", Email = "a@example.test" },
            new NguoiDung { Id = 2, HoTen = "Thợ ảnh B", Email = "b@example.test" },
            new NguoiDung { Id = 3, HoTen = "Admin", Email = "admin@example.test", VaiTro = VaiTroNguoiDung.QuanTriVien });
        await db.SaveChangesAsync();
        chat = new(db, new ChatPresence(TimeProvider.System), Microsoft.Extensions.Options.Options.Create(new EventPhotoFinder.Options.ChatEmailOptions()));
    }

    [Fact]
    public async Task PhotographerCannotReadOrSendToAnotherAccountOrListInbox()
    {
        await chat.SendAsync(Principal(2), 2, "Riêng tư", Guid.NewGuid(), default);
        await Assert.ThrowsAsync<HubException>(() => chat.HistoryAsync(Principal(1), 2, null, default));
        await Assert.ThrowsAsync<HubException>(() => chat.SendAsync(Principal(1), 2, "Xin chào", Guid.NewGuid(), default));
        await Assert.ThrowsAsync<HubException>(() => chat.ConversationsAsync(Principal(1), null, default));
        Assert.Empty(await chat.HistoryAsync(Principal(1), 1, null, default));
    }

    [Fact]
    public async Task AdminCanReplyAndRetryDoesNotDuplicateMessage()
    {
        var request = Guid.NewGuid();
        var first = await chat.SendAsync(Principal(1), 1, " Xin chào ", request, default);
        var retry = await chat.SendAsync(Principal(1), 1, "Xin chào", request, default);
        Assert.Equal(first.Id, retry.Id);
        await chat.SendAsync(Principal(3, "QuanTriVien"), 1, "Tôi có thể hỗ trợ gì?", Guid.NewGuid(), default);
        var history = await chat.HistoryAsync(Principal(1), 1, null, default);
        Assert.Equal(2, history.Count);
        Assert.True(history[1].TuQuanTriVien);
        Assert.Equal("Admin", history[1].TenNguoiGui);
        Assert.Equal("Tôi có thể hỗ trợ gì?", (await chat.ConversationsAsync(Principal(3, "QuanTriVien"), "a@example", default)).Single().TinCuoi);
        await Assert.ThrowsAsync<HubException>(() => chat.SendAsync(Principal(1), 1, "Nội dung khác", request, default));
    }

    [Fact]
    public async Task LockedOrRevokedSessionsAreDeniedAndExcludedFromDelivery()
    {
        var user = await db.NguoiDungs.FindAsync(1);
        user!.DangHoatDong = false; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<HubException>(() => chat.HistoryAsync(Principal(1), 1, null, default));
        await Assert.ThrowsAsync<HubException>(() => chat.SendAsync(Principal(3, "QuanTriVien"), 1, "Xin chào", Guid.NewGuid(), default));
        Assert.DoesNotContain("1:ThoAnh:1", await chat.RecipientsAsync(1, default));
        user.DangHoatDong = true; user.PhienBanXacThuc++; await db.SaveChangesAsync();
        await Assert.ThrowsAsync<HubException>(() => chat.SendAsync(Principal(1), 1, "Cookie cũ", Guid.NewGuid(), default));
        var recipients = await chat.RecipientsAsync(1, default);
        Assert.DoesNotContain("1:ThoAnh:1", recipients);
        Assert.Contains("1:ThoAnh:2", recipients);
        Assert.DoesNotContain("2:ThoAnh:1", recipients);
        await Assert.ThrowsAsync<HubException>(() => chat.HistoryAsync(Principal(1, "QuanTriVien", 2), 2, null, default));
    }

    [Theory]
    [InlineData(0)] [InlineData(2001)]
    public async Task EmptyOrOversizedContentIsRejected(int size) =>
        await Assert.ThrowsAsync<HubException>(() => chat.SendAsync(Principal(1), 1, new string('a', size), Guid.NewGuid(), default));

    [Fact]
    public async Task HistoryPaginationIsOrderedAndDoesNotSkipMessages()
    {
        for (var i = 0; i < 65; i++) db.TinNhanChats.Add(new() { ThoAnhId = 1, NguoiGuiId = 1, NoiDung = $"Tin {i}", MaYeuCau = Guid.NewGuid() });
        await db.SaveChangesAsync();
        var latest = await chat.HistoryAsync(Principal(1), 1, null, default);
        var older = await chat.HistoryAsync(Principal(1), 1, latest[0].Id, default);
        Assert.Equal(50, latest.Count); Assert.Equal(15, older.Count);
        Assert.Equal(65, older.Concat(latest).Select(x => x.Id).Distinct().Count());
        Assert.Equal(older.Concat(latest).Select(x => x.Id).OrderBy(x => x), older.Concat(latest).Select(x => x.Id));
        await Assert.ThrowsAsync<HubException>(() => chat.SendAsync(Principal(1), 1, "Flood", Guid.NewGuid(), default));
    }

    public async Task DisposeAsync() { await db.DisposeAsync(); await connection.DisposeAsync(); }
}
