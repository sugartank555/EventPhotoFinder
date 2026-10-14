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
        return View(new BangDieuKhienVM {
            TenStudio = StudioHienTai.TenStudio,
            TongAlbum = await query.CountAsync(ct),
            TongAnh = await Db.HinhAnhs.CountAsync(x => x.Album.StudioId == StudioId && x.Album.TrangThai != TrangThaiAlbum.DangXoa && x.TrangThaiNhapAnh == TrangThaiXuLy.HoanThanh, ct),
            AlbumSanSang = await query.CountAsync(x => x.NgayHetHan > DateTime.UtcNow && (x.TrangThai == TrangThaiAlbum.SanSang || x.TrangThai == TrangThaiAlbum.SanSangMotPhan), ct),
            JobLoi = await Db.CongViecNens.CountAsync(x => x.Album.StudioId == StudioId && x.TrangThai == TrangThaiCongViec.ThatBai, ct),
            JobChoXuLy = await Db.CongViecNens.CountAsync(x => x.Album.StudioId == StudioId && x.TrangThai == TrangThaiCongViec.ChoXuLy, ct),
            JobDangChay = await Db.CongViecNens.CountAsync(x => x.Album.StudioId == StudioId && x.TrangThai == TrangThaiCongViec.DangChay, ct),
            AlbumThangNay = await albums.MonthlyCountAsync(StudioId, ct),
            Albums = await query.OrderByDescending(x => x.NgayTao).ThenByDescending(x => x.Id).Take(6).ToListAsync(ct),
            Goi = await albums.ActivePlanAsync(StudioId, ct)
        });
    }
}
