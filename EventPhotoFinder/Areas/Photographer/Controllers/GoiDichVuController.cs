using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Services.Photographer;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace EventPhotoFinder.Areas.Photographer.Controllers;
public class GoiDichVuController(UngDungDbContext db, PhotographerAlbumService albums) : CoSoThoAnhController(db)
{
    [HttpGet] public async Task<IActionResult> Index(CancellationToken ct) => View(new GoiDichVuVM {
        Goi = await albums.ActivePlanAsync(StudioId, ct), AlbumThangNay = await albums.MonthlyCountAsync(StudioId, ct),
        LichSu = await Db.DangKyGois.AsNoTracking().Include(x => x.GoiDichVu).Where(x => x.StudioId == StudioId).OrderByDescending(x => x.NgayTao).Take(100).ToListAsync(ct)
    });
}
