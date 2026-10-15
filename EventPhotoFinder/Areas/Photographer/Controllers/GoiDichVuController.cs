using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace EventPhotoFinder.Areas.Photographer.Controllers;
public class GoiDichVuController(UngDungDbContext db, PhotographerAlbumService albums) : CoSoThoAnhController(db)
{
    [HttpGet] public async Task<IActionResult> Index(CancellationToken ct) => View(new GoiDichVuVM {
        CacGoiDangMo = (await Db.GoiDichVus.AsNoTracking().Where(x => x.DangHoatDong).ToListAsync(ct))
            .OrderBy(x => x.GiaDichVu == null).ThenBy(x => x.GiaDichVu).ThenBy(x => x.Id).ToList(),
        Goi = await albums.ActivePlanAsync(StudioId, ct), AlbumThangNay = await albums.MonthlyCountAsync(StudioId, ct),
        AlbumHoatDong=await albums.Quotas.ActiveAlbumCountAsync(StudioId,ct),
        SuDungThang=await albums.Quotas.UsageAsync(StudioId,ct),
        DungLuongDaDung=await new StorageQuotaService(Db).UsedAsync(StudioId,ct),DaDoiSoatDungLuong=StudioHienTai.DaDoiSoatDungLuong,
        LichSu = await Db.DangKyGois.AsNoTracking().Include(x => x.GoiDichVu).Where(x => x.StudioId == StudioId).OrderByDescending(x => x.NgayTao).Take(100).ToListAsync(ct)
    });
}
