using System.Runtime.CompilerServices;
using System.Security.Claims;
using System.Text.Json;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Hubs;

[Authorize(Policy = "ChiThoAnh")]
public sealed class ProcessingHub(UngDungDbContext db) : Hub
{
    public async IAsyncEnumerable<object> Watch(int? albumId, long[] jobIds, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        if (jobIds == null || jobIds.Length > 20) throw new HubException("Danh sách tác vụ không hợp lệ.");
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, Context.ConnectionAborted);
        var ct = stop.Token;
        string? previous = null;
        while (!ct.IsCancellationRequested)
        {
            var userId = int.TryParse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : -1;
            var studio = await db.Studios.AsNoTracking().Where(s => s.NguoiDungId == userId && s.NguoiDung.DangHoatDong && s.NguoiDung.VaiTro == VaiTroNguoiDung.ThoAnh)
                .Select(s => new { s.Id, s.NguoiDung.PhienBanXacThuc }).SingleOrDefaultAsync(ct);
            if (studio == null || Context.User?.FindFirstValue("AuthVersion") != studio.PhienBanXacThuc.ToString())
                throw new HubException("Phiên đăng nhập đã hết hiệu lực.");
            if (albumId.HasValue && !await db.Albums.AnyAsync(a => a.Id == albumId && a.StudioId == studio.Id, ct))
                throw new HubException("Không tìm thấy album của studio.");
            var query = db.CongViecNens.AsNoTracking().Where(j => j.Album.StudioId == studio.Id && (!albumId.HasValue || j.AlbumId == albumId));
            var counts = await query.GroupBy(j => 1).Select(g => new {
                total = g.Count(), waiting = g.Count(j => j.TrangThai == TrangThaiCongViec.ChoXuLy),
                running = g.Count(j => j.TrangThai == TrangThaiCongViec.DangChay),
                failed = g.Count(j => j.TrangThai == TrangThaiCongViec.ThatBai),
                completed = g.Count(j => j.TrangThai == TrangThaiCongViec.HoanThanh),
                progress = g.Sum(j => (long)j.TienDo), latest = g.Max(j => j.Id)
            }).SingleOrDefaultAsync(ct);
            var latest = counts?.latest ?? 0;
            var jobs = await query.Where(j => jobIds.Contains(j.Id) || j.Id == latest)
                .OrderByDescending(j => j.Id).Select(j => new { j.Id, j.TrangThai, j.TienDo, j.SoLanThu, j.MaLoi, j.NoiDungLoi, j.LanThuTiepTheo }).ToListAsync(ct);
            var photos = albumId.HasValue ? await db.HinhAnhs.AsNoTracking().Where(p => p.AlbumId == albumId)
                .GroupBy(p => p.AlbumId).Select(g => new {
                    tongAnh = g.Count(), hoanThanh = g.Count(p => p.TrangThaiNhanDien == TrangThaiXuLy.HoanThanh),
                    loi = g.Count(p => p.TrangThaiNhapAnh == TrangThaiXuLy.ThatBai || p.TrangThaiNhanDien == TrangThaiXuLy.ThatBai),
                    nhapThanhCong = g.Count(p => p.TrangThaiNhapAnh == TrangThaiXuLy.HoanThanh),
                    nhapLoi = g.Count(p => p.TrangThaiNhapAnh == TrangThaiXuLy.ThatBai),
                    nhapCho = g.Count(p => p.TrangThaiNhapAnh == TrangThaiXuLy.ChoXuLy || p.TrangThaiNhapAnh == TrangThaiXuLy.DangXuLy),
                    updated = g.Max(p => p.NgayXuLy)
                }).SingleOrDefaultAsync(ct) : null;
            var album = albumId.HasValue ? await db.Albums.AsNoTracking().Where(a => a.Id == albumId)
                .Select(a => new { a.TrangThai, a.NgayCapNhat }).SingleAsync(ct) : null;
            var snapshot = new { counts, jobs, photos, album };
            var signature = JsonSerializer.Serialize(snapshot);
            if (signature != previous) { previous = signature; yield return snapshot; }
            await Task.Delay(TimeSpan.FromSeconds(1), ct);
        }
    }
}
