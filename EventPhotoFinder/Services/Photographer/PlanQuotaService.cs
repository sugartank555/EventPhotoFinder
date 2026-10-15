using System.Data;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Areas.Photographer.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Services.Photographer;

public sealed class PlanLimitException(string message) : PhotographerException(message);

public sealed class PlanQuotaService(UngDungDbContext db)
{
    public Task<int> ActiveAlbumCountAsync(int studioId,CancellationToken ct) => db.Albums.CountAsync(x=>x.StudioId==studioId && x.NgayHetHan>DateTime.UtcNow && x.TrangThai!=TrangThaiAlbum.HetHan && x.TrangThai!=TrangThaiAlbum.DangXoa,ct);
    public async Task<SuDungGoiThang> UsageAsync(int studioId,CancellationToken ct) =>
        await db.SuDungGoiThangs.AsNoTracking().SingleOrDefaultAsync(x=>x.StudioId==studioId && x.Thang==PhotographerUi.DauThangUtc,ct) ?? new(){StudioId=studioId,Thang=PhotographerUi.DauThangUtc};
    public async Task ConsumeFaceAsync(int studioId,bool scan,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        await PlanSnapshot.LockStudioAsync(db,studioId,ct);
        var plan=(await PlanSnapshot.ActiveAsync(db,studioId,ct))?.GoiDichVu;
        if(plan?.ChoPhepTimKhuonMat!=true)throw new PlanLimitException("Gói không còn quyền tìm khuôn mặt.");
        var month=PhotographerUi.DauThangUtc;
        var usage=await db.SuDungGoiThangs.AsNoTracking().SingleOrDefaultAsync(x=>x.StudioId==studioId && x.Thang==month,ct);
        var isNew=usage==null;usage??=new(){StudioId=studioId,Thang=month};
        var limit=scan?plan.SoAnhQuetKhuonMatMoiThang:plan.SoLuotTimKhuonMatMoiThang;
        var used=scan?usage.SoAnhQuet:usage.SoLuotTim;
        if(limit.HasValue && used>=limit.Value)throw new PlanLimitException(scan?"Đã hết hạn mức quét ảnh khuôn mặt trong tháng. Liên hệ studio để nâng gói hoặc chờ tháng tiếp theo.":"Đã hết lượt tìm khuôn mặt trong tháng của studio. Liên hệ studio để được hỗ trợ.");
        if(isNew)db.SuDungGoiThangs.Add(usage);else db.SuDungGoiThangs.Update(usage);
        if(scan)usage.SoAnhQuet=checked(usage.SoAnhQuet+1);else usage.SoLuotTim=checked(usage.SoLuotTim+1);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);db.Entry(usage).State=EntityState.Detached;
    }
}
