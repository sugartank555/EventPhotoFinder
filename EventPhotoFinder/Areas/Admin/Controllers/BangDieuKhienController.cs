using EventPhotoFinder.Areas.Admin.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Areas.Admin.Controllers;

[Area("Admin")]
[Authorize(Policy = "ChiQuanTriVien")]
public class BangDieuKhienController : Controller
{
    private readonly UngDungDbContext _db;
    public BangDieuKhienController(UngDungDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var now = DateTime.UtcNow;
        var vm = new BangDieuKhienVm
        {
            TongThoAnh = await _db.NguoiDungs.CountAsync(x => x.VaiTro == VaiTroNguoiDung.ThoAnh, ct),
            TongStudio = await _db.Studios.CountAsync(ct),
            TongAlbum = await _db.Albums.CountAsync(ct),
            AlbumDangHoatDong = await _db.Albums.CountAsync(x => x.NgayHetHan > now && x.TrangThai != TrangThaiAlbum.HetHan && x.TrangThai != TrangThaiAlbum.DangXoa, ct),
            TongAnh = await _db.HinhAnhs.CountAsync(ct),
            CongViecLoi = await _db.CongViecNens.CountAsync(x => x.TrangThai == TrangThaiCongViec.ThatBai, ct),
            AlbumMoi = await _db.Albums.AsNoTracking().OrderByDescending(x => x.NgayTao)
                .Select(x => new AlbumTomTat { Id = x.Id, TenAlbum = x.TenAlbum, StudioId = x.StudioId, TenStudio = x.Studio.TenStudio, TrangThai = x.TrangThai, NgayTao = x.NgayTao })
                .Take(10).ToListAsync(ct)
        };
        return View(vm);
    }
}
