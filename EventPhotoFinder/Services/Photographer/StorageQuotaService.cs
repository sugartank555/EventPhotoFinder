using System.Data;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Services.Photographer;

public sealed record StorageLease(string Path,string Token,long Bytes,int StudioId);

public sealed class StorageQuotaService(UngDungDbContext db)
{
    public Task<long> UsedAsync(int studioId,CancellationToken ct) => db.TepLuuTrus.Where(x=>x.StudioId==studioId).SumAsync(x=>x.SoBytes,ct);
    public async Task<StorageLease?> ReserveAsync(string path,long bytes,CancellationToken ct)
    {
        var parts=path.Split('/');
        if(parts.Length<3 || !int.TryParse(parts[1],out var id))return null;
        int? albumId=parts[0]=="albums"?id:null;
        var studioId=albumId.HasValue?await db.Albums.Where(x=>x.Id==id).Select(x=>x.StudioId).SingleAsync(ct):parts[0]=="logos"?id:0;
        if(studioId==0)return null;
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
        await PlanSnapshot.LockStudioAsync(db,studioId,ct);
        var limit=(await PlanSnapshot.ActiveAsync(db,studioId,ct))?.GoiDichVu.DungLuongToiDaBytes;
        var row=await db.TepLuuTrus.AsNoTracking().SingleOrDefaultAsync(x=>x.DuongDan==path,ct);
        if(row?.MaGiuCho!=null && row.GiuChoDen>DateTime.UtcNow)throw new PlanLimitException("Tệp đang được lưu. Vui lòng thử lại sau.");
        var reserved=Math.Max(bytes,row?.SoBytes??0);
        if(limit.HasValue){
            if(!await db.Studios.Where(x=>x.Id==studioId).Select(x=>x.DaDoiSoatDungLuong).SingleAsync(ct))
                throw new PlanLimitException("Cần quản trị viên đối soát dung lượng ảnh cũ trước khi sử dụng gói có giới hạn lưu trữ.");
            var used=await UsedAsync(studioId,ct);
            if(reserved-(row?.SoBytes??0)>Math.Max(0,limit.Value-used))throw new PlanLimitException("Studio đã hết dung lượng lưu trữ của gói. Hãy dọn dữ liệu hoặc nâng gói.");
        }
        var token=Guid.NewGuid().ToString("N");
        if(row==null){row=new(){DuongDan=path,StudioId=studioId,AlbumId=albumId};db.TepLuuTrus.Add(row);}
        else db.TepLuuTrus.Update(row);
        row.SoBytes=reserved;row.MaGiuCho=token;row.GiuChoDen=DateTime.UtcNow.AddMinutes(6);
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);db.Entry(row).State=EntityState.Detached;
        return new(path,token,bytes,studioId);
    }
    public async Task CompleteAsync(StorageLease? lease,CancellationToken ct)
    {
        if(lease==null)return;
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await PlanSnapshot.LockStudioAsync(db,lease.StudioId,ct);
        await db.TepLuuTrus.Where(x=>x.DuongDan==lease.Path && x.MaGiuCho==lease.Token).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.SoBytes,lease.Bytes).SetProperty(x=>x.MaGiuCho,(string?)null).SetProperty(x=>x.GiuChoDen,(DateTime?)null),ct);
        await tx.CommitAsync(ct);
    }
    public async Task RemoveAsync(string? path,int? albumId,CancellationToken ct)
    {
        var rows=db.TepLuuTrus.Where(x=>albumId.HasValue?x.AlbumId==albumId:x.DuongDan==path);
        var studioId=await rows.Select(x=>(int?)x.StudioId).FirstOrDefaultAsync(ct);if(!studioId.HasValue)return;
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await PlanSnapshot.LockStudioAsync(db,studioId.Value,ct);
        await rows.ExecuteDeleteAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<long> ReconcileAsync(int studioId,PrivatePhotoStorage storage,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await PlanSnapshot.LockStudioAsync(db,studioId,ct);
        var studio=await db.Studios.SingleOrDefaultAsync(x=>x.Id==studioId,ct) ?? throw new PhotographerException("Studio không tồn tại.");
        if(await db.TepLuuTrus.AnyAsync(x=>x.StudioId==studioId && x.MaGiuCho!=null && x.GiuChoDen>DateTime.UtcNow,ct))
            throw new PhotographerException("Studio đang có tệp được ghi. Đợi hoàn tất hoặc thử lại sau 6 phút.");
        var entries=new Dictionary<string,TepLuuTru>(StringComparer.Ordinal);
        var albums=await db.Albums.Where(x=>x.StudioId==studioId).Select(x=>x.Id).ToListAsync(ct);
        foreach(var album in albums)await AddAsync($"albums/{album}/",album);
        await AddAsync($"logos/{studioId}/",null);
        await db.TepLuuTrus.Where(x=>x.StudioId==studioId).ExecuteDeleteAsync(ct);
        db.TepLuuTrus.AddRange(entries.Values);studio.DaDoiSoatDungLuong=true;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        foreach(var entry in entries.Values)db.Entry(entry).State=EntityState.Detached;
        return entries.Values.Sum(x=>x.SoBytes);
        async Task AddAsync(string prefix,int? album){
            foreach(var file in await storage.ListAsync(prefix,ct)){
                if(!file.Path.StartsWith(prefix,StringComparison.Ordinal) || file.Bytes<0)throw new IOException("Kết quả đối soát không hợp lệ.");
                entries[file.Path]=new(){DuongDan=file.Path,StudioId=studioId,AlbumId=album,SoBytes=file.Bytes};
            }
        }
    }
}
