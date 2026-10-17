using System.Security.Claims;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Services.Chat;

public sealed record AdminNotificationCounts(long UnreadMessages, int NewRegistrations);

public sealed partial class ChatService
{
    private async Task<NguoiDung> NotificationAdminAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var user = await AuthenticateAsync(principal, ct);
        if (user.VaiTro != VaiTroNguoiDung.QuanTriVien)
            throw new HubException("Chỉ quản trị viên được truy cập thông báo quản trị.");
        return user;
    }

    public async Task<AdminNotificationCounts> AdminNotificationsAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var user = await NotificationAdminAsync(principal, ct);
        var unread = await db.TinNhanChats.LongCountAsync(m => !m.TuQuanTriVien && m.ThoAnh.DangHoatDong &&
            m.ThoAnh.VaiTro == VaiTroNguoiDung.ThoAnh &&
            !db.TrangThaiDocChats.Any(r => r.NguoiDungId == user.Id && r.ThoAnhId == m.ThoAnhId && r.TinNhanCuoiDaDoc >= m.Id), ct);
        var orders = await db.YeuCauDangKyGois.CountAsync(r => r.TrangThai == TrangThaiYeuCauGoi.ChoTuVan &&
            r.Studio.NguoiDung.DangHoatDong && r.Studio.NguoiDung.VaiTro == VaiTroNguoiDung.ThoAnh &&
            !db.YeuCauGoiDaXems.Any(seen => seen.NguoiDungId == user.Id && seen.YeuCauDangKyGoiId == r.Id), ct);
        return new(unread, orders);
    }

    public async Task ReadConversationAsync(ClaimsPrincipal principal, int photographerId, long throughId, CancellationToken ct)
    {
        var user = await NotificationAdminAsync(principal, ct);
        await AuthorizeConversationAsync(user, photographerId, ct);
        // A cursor must identify a real message in this conversation; a future ID must never hide later messages.
        if (throughId <= 0 || !await db.TinNhanChats.AnyAsync(x => x.Id == throughId && x.ThoAnhId == photographerId, ct))
            throw new HubException("Mốc đọc tin nhắn không hợp lệ.");
        var rows = db.TrangThaiDocChats.Where(x => x.NguoiDungId == user.Id && x.ThoAnhId == photographerId);
        var updated = await rows.Where(x => x.TinNhanCuoiDaDoc < throughId)
            .ExecuteUpdateAsync(s => s.SetProperty(x => x.TinNhanCuoiDaDoc, throughId), ct);
        if (updated > 0 || await rows.AnyAsync(ct)) return;
        var state = new TrangThaiDocChat { NguoiDungId = user.Id, ThoAnhId = photographerId, TinNhanCuoiDaDoc = throughId };
        db.TrangThaiDocChats.Add(state);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            db.Entry(state).State = EntityState.Detached;
            if (!await rows.AnyAsync(ct)) throw;
            // Concurrent tabs may create the cursor together. Only move it forward.
            await rows.Where(x => x.TinNhanCuoiDaDoc < throughId)
                .ExecuteUpdateAsync(s => s.SetProperty(x => x.TinNhanCuoiDaDoc, throughId), ct);
        }
    }

    public async Task ReadRegistrationAsync(ClaimsPrincipal principal, int requestId, CancellationToken ct)
    {
        var user = await NotificationAdminAsync(principal, ct);
        if (!await db.YeuCauDangKyGois.AnyAsync(x => x.Id == requestId, ct))
            throw new HubException("Yêu cầu đăng ký không tồn tại.");
        var rows = db.YeuCauGoiDaXems.Where(x => x.NguoiDungId == user.Id && x.YeuCauDangKyGoiId == requestId);
        if (await rows.AnyAsync(ct)) return;
        var state = new YeuCauGoiDaXem { NguoiDungId = user.Id, YeuCauDangKyGoiId = requestId };
        db.YeuCauGoiDaXems.Add(state);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            db.Entry(state).State = EntityState.Detached;
            if (!await rows.AnyAsync(ct)) throw;
        }
    }
}
