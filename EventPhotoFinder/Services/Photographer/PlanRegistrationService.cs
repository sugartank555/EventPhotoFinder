using System.Data;
using System.Security.Claims;
using System.Text.Json;
using EventPhotoFinder.Data;
using EventPhotoFinder.Hubs;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Chat;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using EventPhotoFinder.ViewModels;

namespace EventPhotoFinder.Services.Photographer;

public sealed class PlanRegistrationService(UngDungDbContext db, IHubContext<ChatHub> hub, ILogger<PlanRegistrationService> logger)
{
    public static string Status(TrangThaiYeuCauGoi state) => state switch
    {
        TrangThaiYeuCauGoi.ChoTuVan => "Chờ tư vấn",
        TrangThaiYeuCauGoi.ChoThanhToan => "Chờ thanh toán",
        TrangThaiYeuCauGoi.DaKichHoat => "Đã kích hoạt",
        TrangThaiYeuCauGoi.DaHuy => "Đã hủy",
        _ => "Hết hạn thanh toán"
    };
    public static GoiDichVu Terms(YeuCauDangKyGoi request) => JsonSerializer.Deserialize<GoiDichVu>(request.CauHinhGoi)
        ?? throw new InvalidOperationException("Không đọc được thông tin gói đăng ký.");
    public static bool Pending(YeuCauDangKyGoi request) => request.TrangThai is TrangThaiYeuCauGoi.ChoTuVan or TrangThaiYeuCauGoi.ChoThanhToan;
    public static bool Expired(YeuCauDangKyGoi request) => request.TrangThai == TrangThaiYeuCauGoi.ChoThanhToan && request.HanThanhToan <= DateTime.UtcNow;

    public async Task<PlanChangePreview> PreviewAsync(int studioId, GoiDichVu terms, CachApDungGoi mode, CancellationToken ct)
    {
        var current = await PlanSnapshot.ActiveAsync(db, studioId, ct);
        var start = DateTime.UtcNow;
        if (mode == CachApDungGoi.SauGoiHienTai)
        {
            var last = await db.DangKyGois.Where(x => x.StudioId == studioId && x.TrangThai == TrangThaiDangKyGoi.HoatDong)
                .Select(x => (DateTime?)x.NgayHetHan).MaxAsync(ct);
            if (last > start) start = last.Value;
        }
        return new(current, start, start.AddDays(terms.SoNgayHieuLuc));
    }

    private async Task CheckUpgradeAsync(YeuCauDangKyGoi request, CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        if (await db.DangKyGois.AnyAsync(x => x.StudioId == request.StudioId &&
            x.TrangThai == TrangThaiDangKyGoi.HoatDong && x.NgayBatDau > now && x.NgayHetHan > now, ct))
            throw new PhotographerException("Studio có gói đã được cấp cho kỳ sau. Cần xử lý gói đó trước khi nâng cấp ngay.");
        var current = await PlanSnapshot.ActiveAsync(db, request.StudioId, ct);
        if (current?.Id != request.GoiThayTheId)
            throw new PhotographerException("Gói hiện tại đã thay đổi từ lúc chốt phí. Vui lòng liên hệ CSKH hủy và tạo yêu cầu mới để xác nhận lại.");
    }

    public async Task AcceptUpgradeAsync(ClaimsPrincipal principal, int id, int version, bool accepted, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, false, ct);
        var studioId = await RequestStudioAsync(id, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await LoadLockedAsync(id, studioId, ct);
        if (await OwnerIdAsync(request, ct) != actor.Id) throw new PhotographerException("Bạn không có quyền xử lý yêu cầu này.");
        CheckVersion(request, version);
        if (request.CachApDung != CachApDungGoi.ThayNgay || request.TrangThai != TrangThaiYeuCauGoi.ChoThanhToan || request.GiaChot == null || Expired(request))
            throw new PhotographerException("Yêu cầu chưa chốt phí, đã hết hạn hoặc không còn chờ xác nhận nâng cấp.");
        if (!accepted) throw new PhotographerException("Vui lòng xác nhận phí nâng cấp, thời hạn và quyền lợi mới.");
        await CheckUpgradeAsync(request, ct);
        if (request.NgayKhachXacNhan.HasValue) return;
        request.NgayKhachXacNhan = DateTime.UtcNow;
        request.PhienBan++;
        var body = $"#DK{id:D6} — Khách xác nhận phí nâng cấp {PlanDisplay.Price(request.GiaChot)}, gói {Terms(request).TenGoi}, thời hạn {Terms(request).SoNgayHieuLuc} ngày từ lúc kích hoạt; thay thế gói hiện tại.";
        Audit(request, actor.Id, body);
        var message = Message(actor, actor.Id, body);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await NotifyAsync(message, actor, ct);
    }

    private async Task<NguoiDung> ActorAsync(ClaimsPrincipal principal, bool admin, CancellationToken ct)
    {
        var id = int.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var value) ? value : -1;
        var user = await db.NguoiDungs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, ct);
        if (principal.Identity?.IsAuthenticated != true || user == null || !user.DangHoatDong ||
            principal.FindFirstValue("AuthVersion") != user.PhienBanXacThuc.ToString() ||
            principal.FindFirstValue(ClaimTypes.Role) != user.VaiTro.ToString() ||
            (admin ? user.VaiTro != VaiTroNguoiDung.QuanTriVien : user.VaiTro != VaiTroNguoiDung.ThoAnh))
            throw new PhotographerException("Bạn không có quyền thực hiện thao tác này hoặc phiên đăng nhập đã hết hạn.");
        return user;
    }

    public async Task<int> CreateAsync(ClaimsPrincipal principal, int studioId, int planId, CachApDungGoi mode, string? note, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, false, ct);
        if (!Enum.IsDefined(mode)) throw new PhotographerException("Cách áp dụng gói không hợp lệ.");
        note = note?.Trim();
        if (note?.Length > 1000) throw new PhotographerException("Ghi chú tối đa 1.000 ký tự.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await PlanSnapshot.LockStudioAsync(db, studioId, ct);
        if (!await db.Studios.AnyAsync(x => x.Id == studioId && x.NguoiDungId == actor.Id, ct))
            throw new PhotographerException("Studio không hợp lệ.");
        var existing = await db.YeuCauDangKyGois.Where(x => x.StudioId == studioId && x.GoiDichVuId == planId &&
            (x.TrangThai == TrangThaiYeuCauGoi.ChoTuVan || x.TrangThai == TrangThaiYeuCauGoi.ChoThanhToan)).SingleOrDefaultAsync(ct);
        if (existing != null && !Expired(existing)) return existing.Id;
        if (existing != null)
        {
            existing.TrangThai = TrangThaiYeuCauGoi.HetHan;
            existing.PhienBan++;
            Audit(existing, actor.Id, "Yêu cầu hết hạn thanh toán.");
            await db.SaveChangesAsync(ct);
        }
        var plan = await db.GoiDichVus.AsNoTracking().SingleOrDefaultAsync(x => x.Id == planId && x.DangHoatDong, ct)
            ?? throw new PhotographerException("Gói đã ngừng nhận đăng ký. Vui lòng chọn gói khác.");
        // Bound outstanding work even when requests target different catalog entries.
        if (await db.YeuCauDangKyGois.CountAsync(x => x.StudioId == studioId &&
            (x.TrangThai == TrangThaiYeuCauGoi.ChoTuVan || x.TrangThai == TrangThaiYeuCauGoi.ChoThanhToan), ct) >= 5)
            throw new PhotographerException("Bạn có 5 yêu cầu đang xử lý. Hãy tiếp tục hoặc hủy yêu cầu cũ.");
        var request = new YeuCauDangKyGoi { StudioId = studioId, GoiDichVuId = plan.Id,
            CauHinhGoi = PlanSnapshot.Capture(plan), GiaDeXuat = plan.GiaDichVu, CachApDung = mode };
        db.YeuCauDangKyGois.Add(request);
        await db.SaveChangesAsync(ct);
        var body = $"Yêu cầu đăng ký #DK{request.Id:D6}: {plan.TenGoi} · {plan.SoNgayHieuLuc} ngày · Giá dự kiến: {PlanDisplay.Price(plan.GiaDichVu)}. " +
            (mode == CachApDungGoi.ThayNgay ? "Nâng cấp ngay: CSKH chốt phí để khách xác nhận trước khi thanh toán; gói hiện tại sẽ kết thúc khi gói mới được cấp." : "Nối tiếp sau các gói đã cấp còn thời hạn; nếu chưa có gói thì kích hoạt ngay.") +
            (string.IsNullOrEmpty(note) ? "" : $" Ghi chú: {note}");
        Audit(request, actor.Id, body);
        var message = Message(actor, actor.Id, body);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await NotifyAsync(message, actor, ct);
        return request.Id;
    }

    public async Task QuoteAsync(ClaimsPrincipal principal, int id, int version, decimal price, string instructions, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, true, ct);
        instructions = instructions?.Trim() ?? "";
        if (price < 0 || price > 999999999999999999m || price != decimal.Truncate(price) || instructions.Length is < 1 or > 1000)
            throw new PhotographerException("Nhập giá nguyên VND không âm và hướng dẫn thanh toán từ 1–1.000 ký tự.");
        var studioId = await RequestStudioAsync(id, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await LoadLockedAsync(id, studioId, ct);
        CheckVersion(request, version);
        if (request.TrangThai != TrangThaiYeuCauGoi.ChoTuVan)
            throw new PhotographerException("Chỉ chốt giá cho yêu cầu đang chờ tư vấn. Giá đã chốt không thể sửa; hãy hủy và tạo yêu cầu mới nếu cần.");
        request.GiaChot = price;
        if (request.CachApDung == CachApDungGoi.ThayNgay)
        {
            request.GoiThayTheId = (await PlanSnapshot.ActiveAsync(db, studioId, ct))?.Id;
            await CheckUpgradeAsync(request, ct);
        }
        request.HanThanhToan = DateTime.UtcNow.AddDays(7);
        request.TrangThai = TrangThaiYeuCauGoi.ChoThanhToan;
        request.PhienBan++;
        var body = $"#DK{request.Id:D6} — Đã chốt {PlanDisplay.Price(price)} / {Terms(request).SoNgayHieuLuc} ngày. " +
            $"Hạn thanh toán: {request.HanThanhToan.Value.AddHours(7):dd/MM/yyyy HH:mm} (giờ Việt Nam). " +
            (request.CachApDung == CachApDungGoi.ThayNgay ? "Đây là tổng phí nâng cấp cần thanh toán. Vui lòng mở chi tiết yêu cầu để xác nhận phí và thời hạn mới trước khi chuyển tiền. Gói mới tính đủ thời hạn từ lúc kích hoạt. " : "") + instructions;
        Audit(request, actor.Id, body);
        var ownerId = await OwnerIdAsync(request, ct);
        var message = Message(actor, ownerId, body);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await NotifyAsync(message, actor, ct);
    }

    public async Task ActivateAsync(ClaimsPrincipal principal, int id, int version, string? reference, bool confirmed, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, true, ct);
        var studioId = await RequestStudioAsync(id, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await LoadLockedAsync(id, studioId, ct);
        // A retried confirmation never grants a second subscription.
        if (request.TrangThai == TrangThaiYeuCauGoi.DaKichHoat) return;
        CheckVersion(request, version);
        if (request.TrangThai != TrangThaiYeuCauGoi.ChoThanhToan || request.GiaChot == null || Expired(request))
            throw new PhotographerException("Yêu cầu chưa chốt giá, đã hết hạn hoặc không còn chờ thanh toán. Không thể kích hoạt.");
        if (!confirmed) throw new PhotographerException("Cần xác nhận đã kiểm tra và nhận đủ tiền, hoặc xác nhận gói miễn phí.");
        if (request.CachApDung == CachApDungGoi.ThayNgay)
        {
            if (!request.NgayKhachXacNhan.HasValue)
                throw new PhotographerException("Khách cần xác nhận phí nâng cấp và thời hạn mới trước khi cấp gói.");
            await CheckUpgradeAsync(request, ct);
        }
        reference = reference?.Trim().ToUpperInvariant();
        if (reference?.Length > 200 || (request.GiaChot > 0 && string.IsNullOrEmpty(reference)))
            throw new PhotographerException("Gói trả phí cần mã giao dịch đã đối chiếu (tối đa 200 ký tự).");
        if (!string.IsNullOrEmpty(reference) && await db.YeuCauDangKyGois.AnyAsync(x => x.MaGiaoDich == reference && x.Id != id, ct))
            throw new PhotographerException("Mã giao dịch đã được dùng cho yêu cầu khác.");
        var ownerId = await OwnerIdAsync(request, ct);
        var terms = Terms(request);
        // Freeze rights and duration at request creation; use the final agreed price for the grant.
        terms.GiaDichVu = request.GiaChot;
        var now = DateTime.UtcNow;
        var grants = await db.DangKyGois.Where(x => x.StudioId == request.StudioId &&
            x.TrangThai == TrangThaiDangKyGoi.HoatDong && x.NgayHetHan > now).ToListAsync(ct);
        var start = now;
        if (request.CachApDung == CachApDungGoi.SauGoiHienTai)
            start = grants.Select(x => x.NgayHetHan).Append(now).Max();
        else
        {
            if (grants.Any(x => x.NgayBatDau > now))
                throw new PhotographerException("Studio có gói đã được cấp cho kỳ sau. Cần xử lý gói đó trước khi đổi gói ngay.");
            foreach (var grant in grants)
            {
                grant.NgayHetHan = now;
                grant.TrangThai = TrangThaiDangKyGoi.DaHuy;
            }
        }
        if (terms.SoNgayHieuLuc is < 1 or > 3650 || start.Year > 9980)
            throw new PhotographerException("Thời hạn gói không hợp lệ.");
        var subscription = new DangKyGoi { StudioId = request.StudioId, GoiDichVuId = request.GoiDichVuId,
            CauHinhGoi = PlanSnapshot.Capture(terms), NgayBatDau = start, NgayHetHan = start.AddDays(terms.SoNgayHieuLuc) };
        db.DangKyGois.Add(subscription);
        request.DangKyGoi = subscription;
        request.TrangThai = TrangThaiYeuCauGoi.DaKichHoat;
        request.NgayThanhToan = now;
        request.MaGiaoDich = string.IsNullOrEmpty(reference) ? null : reference;
        request.PhienBan++;
        var body = $"#DK{id:D6} — Đã xác nhận thanh toán {PlanDisplay.Price(request.GiaChot)} và cấp gói {terms.TenGoi}. " +
            $"Hiệu lực {start.AddHours(7):dd/MM/yyyy HH:mm} đến {subscription.NgayHetHan.AddHours(7):dd/MM/yyyy HH:mm} (giờ Việt Nam).";
        Audit(request, actor.Id, body);
        var message = Message(actor, ownerId, body);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await NotifyAsync(message, actor, ct);
    }

    public async Task CancelAsync(ClaimsPrincipal principal, int id, int version, bool admin, CancellationToken ct)
    {
        var actor = await ActorAsync(principal, admin, ct);
        var studioId = await RequestStudioAsync(id, ct);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        var request = await LoadLockedAsync(id, studioId, ct);
        var ownerId = await OwnerIdAsync(request, ct);
        if (!admin && ownerId != actor.Id) throw new PhotographerException("Bạn không có quyền xử lý yêu cầu này.");
        CheckVersion(request, version);
        if (!Pending(request)) throw new PhotographerException("Yêu cầu không còn có thể hủy.");
        request.TrangThai = Expired(request) ? TrangThaiYeuCauGoi.HetHan : TrangThaiYeuCauGoi.DaHuy;
        request.PhienBan++;
        var body = $"#DK{id:D6} — {Status(request.TrangThai)}. Nếu đã chuyển tiền, vui lòng liên hệ CSKH để đối chiếu trước khi tạo yêu cầu khác.";
        Audit(request, actor.Id, body);
        var message = Message(actor, ownerId, body);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        await NotifyAsync(message, actor, ct);
    }

    private async Task<int> RequestStudioAsync(int id, CancellationToken ct) =>
        await db.YeuCauDangKyGois.AsNoTracking().Where(x => x.Id == id).Select(x => (int?)x.StudioId).SingleOrDefaultAsync(ct)
            ?? throw new PhotographerException("Không tìm thấy yêu cầu đăng ký.");

    private async Task<YeuCauDangKyGoi> LoadLockedAsync(int id, int studioId, CancellationToken ct)
    {
        await PlanSnapshot.LockStudioAsync(db, studioId, ct);
        return await db.YeuCauDangKyGois.SingleAsync(x => x.Id == id, ct);
    }
    private async Task<int> OwnerIdAsync(YeuCauDangKyGoi request, CancellationToken ct) =>
        await db.Studios.Where(x => x.Id == request.StudioId && x.NguoiDung.DangHoatDong && x.NguoiDung.VaiTro == VaiTroNguoiDung.ThoAnh)
            .Select(x => (int?)x.NguoiDungId).SingleOrDefaultAsync(ct) ?? throw new PhotographerException("Tài khoản studio đã bị khóa hoặc không tồn tại.");
    private static void CheckVersion(YeuCauDangKyGoi request, int version)
    {
        if (request.PhienBan != version) throw new PhotographerException("Yêu cầu đã thay đổi. Vui lòng tải lại trang trước khi xử lý.");
    }
    private void Audit(YeuCauDangKyGoi request, int actorId, string text) =>
        db.LichSuYeuCauGois.Add(new() { YeuCauDangKyGoi = request, NguoiDungId = actorId, NoiDung = text });
    private TinNhanChat Message(NguoiDung actor, int ownerId, string body)
    {
        var message = new TinNhanChat { ThoAnhId = ownerId, NguoiGuiId = actor.Id, NoiDung = body,
            MaYeuCau = Guid.NewGuid(), TuQuanTriVien = actor.VaiTro == VaiTroNguoiDung.QuanTriVien,
            EmailChoGui = actor.VaiTro == VaiTroNguoiDung.ThoAnh };
        db.TinNhanChats.Add(message);
        return message;
    }
    private async Task NotifyAsync(TinNhanChat message, NguoiDung actor, CancellationToken ct)
    {
        try
        {
            var users = await db.NguoiDungs.AsNoTracking().Where(x => x.DangHoatDong &&
                (x.VaiTro == VaiTroNguoiDung.QuanTriVien || x.Id == message.ThoAnhId))
                .Select(x => new { x.Id, x.VaiTro, x.PhienBanXacThuc }).ToListAsync(ct);
            await hub.Clients.Users(users.Select(x => $"{x.Id}:{x.VaiTro}:{x.PhienBanXacThuc}").ToList())
                .SendAsync("MessageReceived", new ChatMessage(message.Id, message.ThoAnhId, actor.Id, actor.HoTen,
                    message.TuQuanTriVien, message.NoiDung, message.NgayGui, message.MaYeuCau), ct);
        }
        catch (Exception ex)
        {
            // Persisted history remains available when a connection drops after commit.
            logger.LogWarning("Không gửi được cập nhật đăng ký gói qua chat ({ErrorType}).", ex.GetType().Name);
        }
    }
}
