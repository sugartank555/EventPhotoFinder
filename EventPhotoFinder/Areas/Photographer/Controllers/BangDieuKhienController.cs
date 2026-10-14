using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace EventPhotoFinder.Areas.Photographer.Controllers;
public class BangDieuKhienController(UngDungDbContext db, PhotographerAlbumService albums) : CoSoThoAnhController(db)
{
    [HttpGet] public async Task<IActionResult> Index(CancellationToken ct)
    {
        var query = Db.Albums.AsNoTracking().Where(x => x.StudioId == StudioId && x.TrangThai != TrangThaiAlbum.DangXoa);
        var now=DateTime.UtcNow;var soon=now.AddDays(7);
        var expiring=query.Where(x=>x.NgayHetHan>now && x.NgayHetHan<=soon && x.TrangThai!=TrangThaiAlbum.HetHan);
        var jobs=await Db.CongViecNens.AsNoTracking().Where(x=>x.Album.StudioId==StudioId).GroupBy(x=>x.Album.StudioId)
            .Select(g=>new{failed=g.Count(x=>x.TrangThai==TrangThaiCongViec.ThatBai),waiting=g.Count(x=>x.TrangThai==TrangThaiCongViec.ChoXuLy),running=g.Count(x=>x.TrangThai==TrangThaiCongViec.DangChay)}).SingleOrDefaultAsync(ct);
        return View(new BangDieuKhienVM {
            TenStudio = StudioHienTai.TenStudio,
            TongAlbum = await query.CountAsync(ct),
            TongAnh = await Db.HinhAnhs.CountAsync(x => x.Album.StudioId == StudioId && x.Album.TrangThai != TrangThaiAlbum.DangXoa && x.TrangThaiNhapAnh == TrangThaiXuLy.HoanThanh, ct),
            AlbumSanSang = await query.CountAsync(x => x.NgayHetHan > DateTime.UtcNow && (x.TrangThai == TrangThaiAlbum.SanSang || x.TrangThai == TrangThaiAlbum.SanSangMotPhan), ct),
            JobLoi = jobs?.failed ?? 0,
            JobChoXuLy = jobs?.waiting ?? 0,
            JobDangChay = jobs?.running ?? 0,
            TongAlbumSapHetHan=await expiring.CountAsync(ct),
            AlbumsSapHetHan=await expiring.OrderBy(x=>x.NgayHetHan).ThenBy(x=>x.Id).Take(5).ToListAsync(ct),
            AlbumThangNay = await albums.MonthlyCountAsync(StudioId, ct),
            Albums = await query.OrderByDescending(x => x.NgayTao).ThenByDescending(x => x.Id).Take(6).ToListAsync(ct),
            Goi = await albums.ActivePlanAsync(StudioId, ct)
        });
    }
}
