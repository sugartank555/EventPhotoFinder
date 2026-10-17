using System.Security.Claims;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using EventPhotoFinder.Options;
using Microsoft.Extensions.Options;

namespace EventPhotoFinder.Services.Chat;

public sealed record ChatMessage(long Id, int ThoAnhId, int NguoiGuiId, string TenNguoiGui,
    bool TuQuanTriVien, string NoiDung, DateTime NgayGui, Guid MaYeuCau);
public sealed record ChatConversation(int ThoAnhId, string HoTen, string Email, string? TinCuoi, DateTime? NgayGui);

public sealed partial class ChatService(UngDungDbContext db, ChatPresence presence, IOptions<ChatEmailOptions> emailOptions)
{
    public async Task<NguoiDung> AuthenticateAsync(ClaimsPrincipal principal, CancellationToken ct)
    {
        var id = int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var value) ? value : -1;
        var user = await db.NguoiDungs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (principal.Identity?.IsAuthenticated != true || user == null || !user.DangHoatDong ||
            principal.FindFirstValue("AuthVersion") != user.PhienBanXacThuc.ToString() ||
            principal.FindFirstValue(ClaimTypes.Role) != user.VaiTro.ToString() ||
            user.VaiTro is not (VaiTroNguoiDung.ThoAnh or VaiTroNguoiDung.QuanTriVien))
            throw new HubException("Phiên đăng nhập đã hết hiệu lực. Vui lòng đăng nhập lại.");
        return user;
    }

    private async Task AuthorizeConversationAsync(NguoiDung user, int photographerId, CancellationToken ct)
    {
        if (user.VaiTro == VaiTroNguoiDung.ThoAnh && user.Id != photographerId)
            throw new HubException("Bạn không có quyền truy cập cuộc trò chuyện này.");
        if (!await db.NguoiDungs.AnyAsync(x => x.Id == photographerId && x.DangHoatDong && x.VaiTro == VaiTroNguoiDung.ThoAnh, ct))
            throw new HubException("Tài khoản thợ ảnh không tồn tại hoặc đã bị khóa.");
    }

    public async Task<List<ChatConversation>> ConversationsAsync(ClaimsPrincipal principal, string? search, CancellationToken ct)
    {
        var user = await AuthenticateAsync(principal, ct);
        if (user.VaiTro != VaiTroNguoiDung.QuanTriVien) throw new HubException("Chỉ quản trị viên được xem hộp thư.");
        var query = db.NguoiDungs.AsNoTracking().Where(x => x.DangHoatDong && x.VaiTro == VaiTroNguoiDung.ThoAnh);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var key = search.Trim();
            if (key.Length > 150) throw new HubException("Từ khóa quá dài.");
            query = query.Where(x => x.HoTen.Contains(key) || x.Email.Contains(key));
        }
        return await query.Select(x => new { x.Id, x.HoTen, x.Email,
            TinCuoi = db.TinNhanChats.Where(m => m.ThoAnhId == x.Id).OrderByDescending(m => m.Id).Select(m => m.NoiDung).FirstOrDefault(),
            NgayGui = db.TinNhanChats.Where(m => m.ThoAnhId == x.Id).OrderByDescending(m => m.Id).Select(m => (DateTime?)m.NgayGui).FirstOrDefault() })
            .OrderByDescending(x => x.NgayGui).ThenBy(x => x.HoTen).Take(100)
            .Select(x => new ChatConversation(x.Id, x.HoTen, x.Email, x.TinCuoi, x.NgayGui)).ToListAsync(ct);
    }

    public async Task<List<ChatMessage>> HistoryAsync(ClaimsPrincipal principal, int photographerId, long? beforeId, CancellationToken ct)
    {
        var user = await AuthenticateAsync(principal, ct);
        await AuthorizeConversationAsync(user, photographerId, ct);
        var query = db.TinNhanChats.AsNoTracking().Where(x => x.ThoAnhId == photographerId);
        if (beforeId.HasValue) query = query.Where(x => x.Id < beforeId.Value);
        var messages = await Project(query.OrderByDescending(x => x.Id).Take(50)).ToListAsync(ct);
        messages.Reverse();
        return messages;
    }

    public async Task<ChatMessage> SendAsync(ClaimsPrincipal principal, int photographerId, string? content, Guid requestId, CancellationToken ct)
    {
        var user = await AuthenticateAsync(principal, ct);
        await AuthorizeConversationAsync(user, photographerId, ct);
        var body = content?.Trim();
        if (string.IsNullOrWhiteSpace(body) || body.Length > 2000 || requestId == Guid.Empty)
            throw new HubException("Tin nhắn phải có từ 1 đến 2.000 ký tự.");
        var previous = await Project(db.TinNhanChats.Where(x => x.NguoiGuiId == user.Id && x.MaYeuCau == requestId)).SingleOrDefaultAsync(ct);
        if (previous != null) return MatchRetry(previous, photographerId, body);
        // Limit repeated sends per account, including across multiple connections.
        var cutoff = DateTime.UtcNow.AddMinutes(-1);
        if (await db.TinNhanChats.CountAsync(x => x.NguoiGuiId == user.Id && x.NgayGui > cutoff, ct) >= 30)
            throw new HubException("Bạn gửi quá nhanh. Vui lòng chờ một phút.");
        var message = new TinNhanChat { ThoAnhId = photographerId, NguoiGuiId = user.Id,
            TuQuanTriVien = user.VaiTro == VaiTroNguoiDung.QuanTriVien, NoiDung = body, MaYeuCau = requestId };
        if (!message.TuQuanTriVien && emailOptions.Value.Enabled)
            message.EmailChoGui = !await AnyAdminOnlineAsync(ct);
        db.TinNhanChats.Add(message);
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException)
        {
            db.Entry(message).State = EntityState.Detached;
            previous = await Project(db.TinNhanChats.Where(x => x.NguoiGuiId == user.Id && x.MaYeuCau == requestId)).SingleOrDefaultAsync(ct);
            if (previous == null) throw;
            return MatchRetry(previous, photographerId, body);
        }
        return new(message.Id, photographerId, user.Id, user.HoTen, message.TuQuanTriVien, body, message.NgayGui, requestId);
    }

    private static ChatMessage MatchRetry(ChatMessage previous, int photographerId, string body)
    {
        if (previous.ThoAnhId != photographerId || previous.NoiDung != body)
            throw new HubException("Mã gửi tin nhắn đã được sử dụng.");
        return previous;
    }

    public async Task<List<string>> RecipientsAsync(int photographerId, CancellationToken ct)
    {
        var users = await db.NguoiDungs.Where(x => x.DangHoatDong &&
            (x.VaiTro == VaiTroNguoiDung.QuanTriVien || (x.Id == photographerId && x.VaiTro == VaiTroNguoiDung.ThoAnh)))
            .Select(x => new { x.Id, x.VaiTro, x.PhienBanXacThuc }).ToListAsync(ct);
        return users.Select(x => $"{x.Id}:{x.VaiTro}:{x.PhienBanXacThuc}").ToList();
    }

    public async Task<bool> AnyAdminOnlineAsync(CancellationToken ct)
    {
        var admins = await db.NguoiDungs.AsNoTracking().Where(x => x.DangHoatDong && x.VaiTro == VaiTroNguoiDung.QuanTriVien)
            .Select(x => new { x.Id, x.PhienBanXacThuc }).ToListAsync(ct);
        return presence.AnyOnline(admins.Select(x => $"{x.Id}:QuanTriVien:{x.PhienBanXacThuc}"));
    }

    private static IQueryable<ChatMessage> Project(IQueryable<TinNhanChat> query) => query.Select(x =>
        new ChatMessage(x.Id, x.ThoAnhId, x.NguoiGuiId, x.NguoiGui.HoTen, x.TuQuanTriVien, x.NoiDung, x.NgayGui, x.MaYeuCau));
}
