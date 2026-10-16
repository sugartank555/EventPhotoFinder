using EventPhotoFinder.Services.Photographer;
using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace EventPhotoFinder.Areas.Photographer.Controllers;
public class CongViecController(UngDungDbContext db, PhotographerAlbumService albums) : CoSoThoAnhController(db)
{
    [HttpGet] public async Task<IActionResult> Index(TrangThaiCongViec? trangThai, int? albumId, int trang = 1, CancellationToken ct = default)
    {
        if (albumId.HasValue && await LayAlbumAsync(albumId.Value, ct) == null) return NotFound();
        var query = Db.CongViecNens.AsNoTracking().Include(x => x.Album).Where(x => x.Album.StudioId == StudioId);
        if (trangThai.HasValue) query = query.Where(x => x.TrangThai == trangThai.Value);
        if (albumId.HasValue) query = query.Where(x => x.AlbumId == albumId.Value);
        var model = new CongViecDanhSachVM { Tong = await query.CountAsync(ct), TrangThai = trangThai, AlbumId = albumId, KichThuoc = 20 };
        model.Trang = Math.Clamp(trang, 1, model.SoTrang);
        model.Jobs = await query.OrderByDescending(x => x.Id).Skip((model.Trang - 1) * model.KichThuoc).Take(model.KichThuoc).ToListAsync(ct);
        return Request.Headers["X-Processing-Partial"] == "1" ? PartialView("_JobTable", model) : View(model);
    }
    [HttpPost] public async Task<IActionResult> ThuLai(long id, CancellationToken ct)
    {
        var job = await Db.CongViecNens.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id && x.Album.StudioId == StudioId, ct);
        if (job == null) return NotFound();
        return await ThaoTacAsync(() => albums.RetryJobAsync(StudioId, id, ct), "Đã đưa tác vụ trở lại hàng đợi.", nameof(Index), "CongViec", new { albumId = job.AlbumId });
    }}

