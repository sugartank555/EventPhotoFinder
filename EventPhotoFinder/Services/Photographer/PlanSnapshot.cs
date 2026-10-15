using System.Text.Json;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Services.Photographer;

public static class PlanSnapshot
{
    public static string Capture(GoiDichVu p) => JsonSerializer.Serialize(new GoiDichVu {
        Id=p.Id,TenGoi=p.TenGoi,MoTa=p.MoTa,SoAlbumToiDaMoiThang=p.SoAlbumToiDaMoiThang,
        SoAnhToiDaMoiAlbum=p.SoAnhToiDaMoiAlbum,SoNgayLuuToiDa=p.SoNgayLuuToiDa,
        ChoPhepTimKhuonMat=p.ChoPhepTimKhuonMat,DangHoatDong=true,GiaDichVu=p.GiaDichVu,
        SoNgayHieuLuc=p.SoNgayHieuLuc,DungLuongToiDaBytes=p.DungLuongToiDaBytes,
        SoAlbumHoatDongToiDa=p.SoAlbumHoatDongToiDa,SoAnhQuetKhuonMatMoiThang=p.SoAnhQuetKhuonMatMoiThang,
        SoLuotTimKhuonMatMoiThang=p.SoLuotTimKhuonMatMoiThang
    });
    public static GoiDichVu Effective(DangKyGoi subscription) => subscription.CauHinhGoi==null?subscription.GoiDichVu:
        JsonSerializer.Deserialize<GoiDichVu>(subscription.CauHinhGoi) ?? throw new InvalidOperationException("Không đọc được quyền lợi gói đã cấp.");
    public static async Task<DangKyGoi?> ActiveAsync(UngDungDbContext db,int studioId,CancellationToken ct)
    {
        var now=DateTime.UtcNow;
        var sub=await db.DangKyGois.AsNoTracking().Include(x=>x.GoiDichVu)
            .Where(x=>x.StudioId==studioId && x.TrangThai==TrangThaiDangKyGoi.HoatDong && x.NgayBatDau<=now && x.NgayHetHan>now && (x.CauHinhGoi!=null || x.GoiDichVu.DangHoatDong))
            .OrderByDescending(x=>x.NgayHetHan).ThenByDescending(x=>x.Id).FirstOrDefaultAsync(ct);
        if(sub!=null)sub.GoiDichVu=Effective(sub);
        return sub;
    }
    public static async Task LockStudioAsync(UngDungDbContext db,int studioId,CancellationToken ct)
    {
        if(db.Database.IsSqlServer())await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource={"photographer:studio:"+studioId}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r<0 THROW 51000,'Studio lock unavailable',1;",ct);
    }
}
