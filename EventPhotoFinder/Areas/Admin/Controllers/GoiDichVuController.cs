using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

namespace EventPhotoFinder.Areas.Admin.Controllers;

public class GoiDichVuForm
{
    [Required, StringLength(100)] public string TenGoi { get; set; } = "";
    [StringLength(1000)] public string? MoTa { get; set; }
    [Range(0, int.MaxValue)] public int SoAlbumToiDaMoiThang { get; set; }
    [Range(0, int.MaxValue)] public int SoAnhToiDaMoiAlbum { get; set; }
    [Range(1, int.MaxValue)] public int SoNgayLuuToiDa { get; set; } = 7;
    public bool ChoPhepTimKhuonMat { get; set; }
    public bool DangHoatDong { get; set; } = true;
    [ModelBinder(BinderType=typeof(EventPhotoFinder.Services.InvariantDecimalBinder))]
    [Range(typeof(decimal),"0","999999999999999999")] public decimal? GiaDichVu { get; set; }
    [Range(1,3650)] public int SoNgayHieuLuc { get; set; } = 30;
    [ModelBinder(BinderType=typeof(EventPhotoFinder.Services.InvariantDecimalBinder))]
    [Range(typeof(decimal),"0","1000000")] public decimal? DungLuongToiDaGiB { get; set; }
    [Range(0,int.MaxValue)] public int? SoAlbumHoatDongToiDa { get; set; }
    [Range(0,int.MaxValue)] public int? SoAnhQuetKhuonMatMoiThang { get; set; }
    [Range(0,int.MaxValue)] public int? SoLuotTimKhuonMatMoiThang { get; set; }
}

[Area("Admin")]
[Authorize(Policy = "ChiQuanTriVien")]
public class GoiDichVuController : Controller
{
    private readonly UngDungDbContext _db;
    public GoiDichVuController(UngDungDbContext db) => _db = db;

    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct) => View(await _db.GoiDichVus.AsNoTracking().OrderBy(x => x.Id).ToListAsync(ct));

    [HttpGet]
    public IActionResult TaoMoi() => View(new GoiDichVuForm());

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> TaoMoi(GoiDichVuForm form, CancellationToken ct)
    {
        ValidatePrice(form);
        if (!ModelState.IsValid) return View(form);
        var item = new GoiDichVu();
        GanGiaTri(item, form);
        _db.GoiDichVus.Add(item);
        await _db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> ChinhSua(int id, CancellationToken ct)
    {
        var x = await _db.GoiDichVus.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (x == null) return NotFound();
        return View(new GoiDichVuForm
        {
            TenGoi = x.TenGoi, MoTa = x.MoTa,
            SoAlbumToiDaMoiThang = x.SoAlbumToiDaMoiThang,
            SoAnhToiDaMoiAlbum = x.SoAnhToiDaMoiAlbum,
            SoNgayLuuToiDa = x.SoNgayLuuToiDa,
            ChoPhepTimKhuonMat = x.ChoPhepTimKhuonMat,
            DangHoatDong = x.DangHoatDong,
            GiaDichVu=x.GiaDichVu,SoNgayHieuLuc=x.SoNgayHieuLuc,DungLuongToiDaGiB=x.DungLuongToiDaBytes.HasValue?GiB(x.DungLuongToiDaBytes.Value):null,
            SoAlbumHoatDongToiDa=x.SoAlbumHoatDongToiDa,SoAnhQuetKhuonMatMoiThang=x.SoAnhQuetKhuonMatMoiThang,SoLuotTimKhuonMatMoiThang=x.SoLuotTimKhuonMatMoiThang
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ChinhSua(int id, GoiDichVuForm form, CancellationToken ct)
    {
        ValidatePrice(form);
        if (!ModelState.IsValid) return View(form);
        var item = await _db.GoiDichVus.FindAsync(new object[] { id }, ct);
        if (item == null) return NotFound();
        GanGiaTri(item, form);
        await _db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DoiTrangThai(int id, bool kichHoat, CancellationToken ct)
    {
        var x = await _db.GoiDichVus.FindAsync(new object[] { id }, ct);
        if (x == null) return NotFound();
        x.DangHoatDong = kichHoat;
        await _db.SaveChangesAsync(ct);
        return RedirectToAction(nameof(Index));
    }

    private static void GanGiaTri(GoiDichVu x, GoiDichVuForm f)
    {
        x.TenGoi = f.TenGoi.Trim(); x.MoTa = f.MoTa?.Trim();
        x.SoAlbumToiDaMoiThang = f.SoAlbumToiDaMoiThang;
        x.SoAnhToiDaMoiAlbum = f.SoAnhToiDaMoiAlbum;
        x.SoNgayLuuToiDa = f.SoNgayLuuToiDa;
        x.ChoPhepTimKhuonMat = f.ChoPhepTimKhuonMat;
        x.DangHoatDong = f.DangHoatDong;
        x.GiaDichVu=f.GiaDichVu;x.SoNgayHieuLuc=f.SoNgayHieuLuc;
        if(!f.DungLuongToiDaGiB.HasValue)x.DungLuongToiDaBytes=null;
        else if(!x.DungLuongToiDaBytes.HasValue || GiB(x.DungLuongToiDaBytes.Value)!=f.DungLuongToiDaGiB.Value)
            x.DungLuongToiDaBytes=(long)decimal.Floor(f.DungLuongToiDaGiB.Value*1073741824m);
        x.SoAlbumHoatDongToiDa=f.SoAlbumHoatDongToiDa;x.SoAnhQuetKhuonMatMoiThang=f.SoAnhQuetKhuonMatMoiThang;x.SoLuotTimKhuonMatMoiThang=f.SoLuotTimKhuonMatMoiThang;
    }
    private static decimal GiB(long bytes)=>decimal.Round(bytes/1073741824m,2,MidpointRounding.AwayFromZero);
    private void ValidatePrice(GoiDichVuForm form){
        if(form.GiaDichVu.HasValue && form.GiaDichVu%1!=0)ModelState.AddModelError(nameof(form.GiaDichVu),"Giá VND phải là số nguyên.");
        if(form.DungLuongToiDaGiB.HasValue && form.DungLuongToiDaGiB*100%1!=0)ModelState.AddModelError(nameof(form.DungLuongToiDaGiB),"Dung lượng GiB dùng tối đa 2 chữ số thập phân.");
    }
}
