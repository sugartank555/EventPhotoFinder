using System.Data;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.GoogleDrive;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Services.Photographer;

public sealed class AlbumCleanupService(UngDungDbContext db,PrivatePhotoStorage storage,ILogger<AlbumCleanupService> logger)
{
    public async Task<bool> ProcessNextAsync(CancellationToken ct)
    {
        var now=DateTime.UtcNow;
        var candidates=db.CongViecNens.Where(j=>j.LoaiCongViec==LoaiCongViec.DonDepAlbum &&
            (j.TrangThai==TrangThaiCongViec.ChoXuLy && (j.LanThuTiepTheo==null || j.LanThuTiepTheo<=now) ||
             j.TrangThai==TrangThaiCongViec.DangChay && j.ThoiDiemHetHanKhoa<now));
        var id=await candidates.OrderBy(j=>j.Id).Select(j=>(long?)j.Id).FirstOrDefaultAsync(ct);if(id==null)return false;
        var owner=Guid.NewGuid().ToString("N");
        if(await candidates.Where(j=>j.Id==id).ExecuteUpdateAsync(s=>s.SetProperty(j=>j.TrangThai,TrangThaiCongViec.DangChay)
            .SetProperty(j=>j.MaWorker,owner).SetProperty(j=>j.ThoiDiemHetHanKhoa,now.AddMinutes(5)),ct)!=1)return true;
        var job=await db.CongViecNens.SingleAsync(j=>j.Id==id,ct);
        try {
            if(job.SoLanThu>=job.SoLanThuToiDa)throw new DriveException("CLEANUP_ATTEMPTS","Đã hết lượt dọn dữ liệu, cần quản trị viên kiểm tra.");
            job.SoLanThu++;job.NgayBatDau=now;await db.SaveChangesAsync(ct);
            var album=await db.Albums.AsNoTracking().SingleAsync(a=>a.Id==job.AlbumId,ct);
            if(album.TrangThai!=TrangThaiAlbum.DangXoa && album.TrangThai!=TrangThaiAlbum.HetHan && album.NgayHetHan>now)
                throw new DriveException("CLEANUP_ACTIVE","Không được dọn album còn hoạt động.");
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromMinutes(4));
            await storage.DeleteAlbumAsync(album.Id,deadline.Token);
            await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);
            if(db.Database.IsSqlServer())await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource={"photographer:album:"+album.Id}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r<0 THROW 51000,'Album lock unavailable',1;",ct);
            await db.Entry(job).ReloadAsync(ct);
            if(job.MaWorker!=owner || job.TrangThai!=TrangThaiCongViec.DangChay)throw new DriveException("CLEANUP_STOPPED","Tác vụ dọn đã dừng.");
            var fresh=await db.Albums.SingleAsync(a=>a.Id==album.Id,ct);
            if(fresh.TrangThai!=TrangThaiAlbum.DangXoa && fresh.TrangThai!=TrangThaiAlbum.HetHan && fresh.NgayHetHan>DateTime.UtcNow)
                throw new DriveException("CLEANUP_ACTIVE","Không được dọn album còn hoạt động.");
            fresh.AnhBiaId=null;
            await db.SaveChangesAsync(ct);
            await db.CongViecNens.Where(j=>j.AlbumId==album.Id && j.HinhAnhId!=null).ExecuteUpdateAsync(s=>s.SetProperty(j=>j.HinhAnhId,(int?)null),ct);
            await db.KhuonMatAnhs.Where(f=>f.HinhAnh.AlbumId==album.Id).ExecuteDeleteAsync(ct);
            await db.HinhAnhs.Where(p=>p.AlbumId==album.Id).ExecuteDeleteAsync(ct);
            if(job.TienDo<50) {
                // A second durable sweep catches cached downloads/uploads that were in flight at deletion.
                job.TienDo=50;job.TrangThai=TrangThaiCongViec.ChoXuLy;job.LanThuTiepTheo=DateTime.UtcNow.AddMinutes(15);job.SoLanThu=0;
            } else {job.TienDo=100;job.TrangThai=TrangThaiCongViec.HoanThanh;job.NgayHoanThanh=DateTime.UtcNow;job.LanThuTiepTheo=null;}
            job.MaWorker=null;job.ThoiDiemHetHanKhoa=null;job.MaLoi=null;job.NoiDungLoi=null;
            await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
        }
        catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
        catch(Exception ex) {
            db.ChangeTracker.Clear();var error=ex is DriveException known?known:DriveImportFailures.Classify(ex);
            var retry=error.Transient && job.SoLanThu<job.SoLanThuToiDa;
            var retryAt=DateTime.UtcNow.AddSeconds(Math.Min(300,15*Math.Pow(2,job.SoLanThu-1)));
            await db.CongViecNens.Where(j=>j.Id==id && j.MaWorker==owner && j.TrangThai==TrangThaiCongViec.DangChay)
                .ExecuteUpdateAsync(s=>s.SetProperty(j=>j.TrangThai,retry?TrangThaiCongViec.ChoXuLy:TrangThaiCongViec.ThatBai)
                .SetProperty(j=>j.MaLoi,error.Code).SetProperty(j=>j.NoiDungLoi,"Chưa dọn xong dữ liệu album. Kiểm tra kết nối/quyền List và Delete trên R2 rồi thử lại.")
                .SetProperty(j=>j.LanThuTiepTheo,retry?(DateTime?)retryAt:null).SetProperty(j=>j.MaWorker,(string?)null)
                .SetProperty(j=>j.ThoiDiemHetHanKhoa,(DateTime?)null),ct);
            logger.LogWarning("Dọn album {AlbumId} chưa hoàn tất: {Code}",job.AlbumId,error.Code);
        }
        return true;
    }
}

public sealed class AlbumCleanupWorker(IServiceScopeFactory scopes,ILogger<AlbumCleanupWorker> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while(!ct.IsCancellationRequested) {
            try {using var scope=scopes.CreateScope();if(await scope.ServiceProvider.GetRequiredService<AlbumCleanupService>().ProcessNextAsync(ct))continue;}
            catch(OperationCanceledException)when(ct.IsCancellationRequested){break;}
            catch(Exception ex){logger.LogError(ex,"Không chạy được worker dọn album.");}
            await Task.Delay(1000,ct);
        }
    }
}
