using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Chat;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class ChatTests
{
    [Fact]
    public async Task NotificationsCountIncomingMessagesAndPersistMonotonicReadCursorsPerAdmin()
    {
        db.NguoiDungs.Add(new NguoiDung { Id = 4, HoTen = "Admin B", Email = "admin-b@test.test", VaiTro = VaiTroNguoiDung.QuanTriVien });
        await db.SaveChangesAsync();
        var first = await chat.SendAsync(Principal(1), 1, "Tin một", Guid.NewGuid(), default);
        var second = await chat.SendAsync(Principal(1), 1, "Tin hai", Guid.NewGuid(), default);
        await chat.SendAsync(Principal(2), 2, "Tin studio khác", Guid.NewGuid(), default);
        await chat.SendAsync(Principal(3, "QuanTriVien"), 1, "Trả lời", Guid.NewGuid(), default);
        Assert.Equal(3, (await chat.AdminNotificationsAsync(Principal(3, "QuanTriVien"), default)).UnreadMessages);
        await chat.ReadConversationAsync(Principal(3, "QuanTriVien"), 1, second.Id, default);
        await chat.ReadConversationAsync(Principal(3, "QuanTriVien"), 1, first.Id, default);
        Assert.Equal(1, (await chat.AdminNotificationsAsync(Principal(3, "QuanTriVien"), default)).UnreadMessages);
        Assert.Equal(3, (await chat.AdminNotificationsAsync(Principal(4, "QuanTriVien"), default)).UnreadMessages);
        await using var reloaded = new UngDungDbContext(new DbContextOptionsBuilder<UngDungDbContext>().UseSqlite(connection).Options);
        var freshChat = new ChatService(reloaded, new ChatPresence(TimeProvider.System), Microsoft.Extensions.Options.Options.Create(new EventPhotoFinder.Options.ChatEmailOptions()));
        Assert.Equal(1, (await freshChat.AdminNotificationsAsync(Principal(3, "QuanTriVien"), default)).UnreadMessages);
        await chat.SendAsync(Principal(1), 1, "Tin mới sau khi đọc", Guid.NewGuid(), default);
        Assert.Equal(2, (await freshChat.AdminNotificationsAsync(Principal(3, "QuanTriVien"), default)).UnreadMessages);
    }

    [Fact]
    public async Task NotificationsRejectPhotographersForgedSessionsAndInvalidReadMarkers()
    {
        var message = await chat.SendAsync(Principal(1), 1, "Tin", Guid.NewGuid(), default);
        await Assert.ThrowsAsync<HubException>(() => chat.AdminNotificationsAsync(Principal(1), default));
        await Assert.ThrowsAsync<HubException>(() => chat.ReadConversationAsync(Principal(1), 1, message.Id, default));
        await Assert.ThrowsAsync<HubException>(() => chat.ReadRegistrationAsync(Principal(1), 1, default));
        await Assert.ThrowsAsync<HubException>(() => chat.ReadConversationAsync(Principal(3, "QuanTriVien"), 2, message.Id, default));
        await Assert.ThrowsAsync<HubException>(() => chat.ReadConversationAsync(Principal(3, "QuanTriVien"), 1, message.Id + 999, default));
        await Assert.ThrowsAsync<HubException>(() => chat.AdminNotificationsAsync(Principal(1, "QuanTriVien"), default));
        (await db.NguoiDungs.FindAsync(3))!.PhienBanXacThuc++;
        await db.SaveChangesAsync();
        await Assert.ThrowsAsync<HubException>(() => chat.AdminNotificationsAsync(Principal(3, "QuanTriVien"), default));
        Assert.Empty(await db.TrangThaiDocChats.ToListAsync());
    }

    [Fact]
    public async Task NotificationsOnlyCountUnseenNewRegistrationsAndKeepEachAdminIndependent()
    {
        db.NguoiDungs.Add(new NguoiDung { Id = 4, HoTen = "Admin B", Email = "admin-b@test.test", VaiTro = VaiTroNguoiDung.QuanTriVien });
        var studio = new Studio { NguoiDungId = 1, TenStudio = "Studio" };
        var plan = new GoiDichVu { TenGoi = "Offer" };
        var first = new YeuCauDangKyGoi { Studio = studio, GoiDichVu = plan, CauHinhGoi = PlanSnapshot.Capture(plan) };
        var second = new YeuCauDangKyGoi { Studio = studio, GoiDichVu = new GoiDichVu { TenGoi = "Other offer" }, CauHinhGoi = PlanSnapshot.Capture(plan) };
        db.AddRange(first, second);
        await db.SaveChangesAsync();
        Assert.Equal(2, (await chat.AdminNotificationsAsync(Principal(3, "QuanTriVien"), default)).NewRegistrations);
        await chat.ReadRegistrationAsync(Principal(3, "QuanTriVien"), second.Id, default);
        await chat.ReadRegistrationAsync(Principal(3, "QuanTriVien"), second.Id, default);
        Assert.Equal(1, (await chat.AdminNotificationsAsync(Principal(3, "QuanTriVien"), default)).NewRegistrations);
        Assert.Equal(2, (await chat.AdminNotificationsAsync(Principal(4, "QuanTriVien"), default)).NewRegistrations);
        first.TrangThai = TrangThaiYeuCauGoi.DaHuy;
        await db.SaveChangesAsync();
        Assert.Equal(0, (await chat.AdminNotificationsAsync(Principal(3, "QuanTriVien"), default)).NewRegistrations);
        Assert.Equal(1, (await chat.AdminNotificationsAsync(Principal(4, "QuanTriVien"), default)).NewRegistrations);
        await Assert.ThrowsAsync<HubException>(() => chat.ReadRegistrationAsync(Principal(3, "QuanTriVien"), 99999, default));
    }
}
