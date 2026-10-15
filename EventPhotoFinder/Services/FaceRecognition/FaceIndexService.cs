using System.Data;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Services.GoogleDrive;
using EventPhotoFinder.Services.Photographer;
using Microsoft.EntityFrameworkCore;
namespace EventPhotoFinder.Services.FaceRecognition;
public sealed class FaceIndexService(UngDungDbContext db, DriveOriginalService originals, IFaceEngine engine, PhotographerAlbumService plans)
{
    public async Task QueueAsync(int studioId,int albumId,CancellationToken ct)
    {
        if(!engine.Ready) throw new PhotographerException("Chưa cài model YuNet/SFace trên máy chủ.");
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await LockAsync(albumId,ct);
        var album=await db.Albums.SingleOrDefaultAsync(x=>x.Id==albumId && x.StudioId==studioId,ct) ?? throw new PhotographerException("Không tìm thấy album.");
        if(!PhotographerUi.ConHieuLuc(album)) throw new PhotographerException("Album đã hết hạn hoặc đang xóa.");
        var plan=await plans.ActivePlanAsync(studioId,ct);
        if(plan?.GoiDichVu.ChoPhepTimKhuonMat!=true) throw new PhotographerException("Cần gói đang hoạt động có tìm khuôn mặt.");
        if(await db.CongViecNens.AnyAsync(x=>x.AlbumId==albumId && (x.TrangThai==TrangThaiCongViec.ChoXuLy || x.TrangThai==TrangThaiCongViec.DangChay),ct)) throw new PhotographerException("Album đang có tác vụ. Đợi tác vụ hoàn tất rồi quét khuôn mặt.");
        var scanCount=await db.HinhAnhs.CountAsync(x=>x.AlbumId==albumId && x.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh,ct);
        if(scanCount==0)throw new PhotographerException("Chưa có ảnh nhập thành công để quét.");
        if(plan.GoiDichVu.SoAnhQuetKhuonMatMoiThang is int maxScans){
            var used=(await plans.Quotas.UsageAsync(studioId,ct)).SoAnhQuet;
            if(scanCount>Math.Max(0,maxScans-used))throw new PlanLimitException("Số lượt quét còn lại không đủ để quét lại toàn bộ album. Dữ liệu khuôn mặt hiện có được giữ nguyên; hãy nâng gói hoặc chờ tháng tiếp theo.");
        }
        await db.KhuonMatAnhs.Where(x=>x.HinhAnh.AlbumId==albumId).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.ConHieuLuc,false),ct);
        await db.HinhAnhs.Where(x=>x.AlbumId==albumId && x.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.TrangThaiNhanDien,TrangThaiXuLy.ChoXuLy),ct);
        db.CongViecNens.Add(new CongViecNen{AlbumId=albumId,LoaiCongViec=LoaiCongViec.XuLyKhuonMat});
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);
    }
    public async Task<bool> ProcessNextAsync(CancellationToken ct)
    {
        var now=DateTime.UtcNow;var owner=Guid.NewGuid().ToString("N");
        var query=db.CongViecNens.Where(x=>x.LoaiCongViec==LoaiCongViec.XuLyKhuonMat && ((x.TrangThai==TrangThaiCongViec.ChoXuLy && (x.LanThuTiepTheo==null || x.LanThuTiepTheo<=now)) || (x.TrangThai==TrangThaiCongViec.DangChay && x.ThoiDiemHetHanKhoa<now)));
        var id=await query.OrderBy(x=>x.Id).Select(x=>(long?)x.Id).FirstOrDefaultAsync(ct);if(id==null)return false;
        if(await query.Where(x=>x.Id==id).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.TrangThai,TrangThaiCongViec.DangChay).SetProperty(x=>x.MaWorker,owner).SetProperty(x=>x.ThoiDiemHetHanKhoa,now.AddMinutes(10)),ct)!=1)return true;
        var job=await db.CongViecNens.SingleAsync(x=>x.Id==id,ct);
        try
        {
            if(job.SoLanThu>=job.SoLanThuToiDa)throw new FaceException("Đã hết số lần thử quét.");
            job.SoLanThu++;job.NgayBatDau=now;job.MaLoi=null;job.NoiDungLoi=null;await db.SaveChangesAsync(ct);
            if(!engine.Ready)throw new FaceException("Thiếu model nhận diện YuNet/SFace trên máy chủ.");
            var album=await db.Albums.AsNoTracking().SingleAsync(x=>x.Id==job.AlbumId,ct);
            if(!PhotographerUi.ConHieuLuc(album))throw new FaceException("Album đã hết hạn hoặc đang xóa.");
            var plan=await plans.ActivePlanAsync(album.StudioId,ct);if(plan?.GoiDichVu.ChoPhepTimKhuonMat!=true)throw new FaceException("Gói không còn quyền nhận diện khuôn mặt.");
            var photos=await db.HinhAnhs.AsNoTracking().Where(x=>x.AlbumId==job.AlbumId && x.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh && (job.HinhAnhId==null || x.Id==job.HinhAnhId)).OrderBy(x=>x.Id).ToListAsync(ct);
            var done=0;var failures=0;
            foreach(var photo in photos)
            {
                ct.ThrowIfCancellationRequested();
                await ApplyAsync(job,owner,photo,async current=>{current.TrangThaiNhanDien=TrangThaiXuLy.DangXuLy;await Task.CompletedTask;},ct);
                IReadOnlyList<DetectedFace>? faces=null;string? error=null;
                try { var path=await originals.GetPathAsync(photo,ct);try{await plans.Quotas.ConsumeFaceAsync(album.StudioId,true,ct);faces=await engine.AnalyzeFileAsync(path,true,ct);}finally{originals.ReleaseLocalPath(path);} }
                catch(PlanLimitException){throw;}
                catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
                catch(FaceException ex){error=ex.Message;}
                catch(DriveException ex){error=ex.Message;}
                catch(Exception){error="Không quét được ảnh. Kiểm tra model, ảnh gốc và bộ nhớ máy chủ.";}
                done++;if(error!=null)failures++;
                await ApplyAsync(job,owner,photo,async current=>{
                    await db.KhuonMatAnhs.Where(x=>x.HinhAnhId==photo.Id).ExecuteDeleteAsync(ct);
                    if(faces!=null)foreach(var face in faces)db.KhuonMatAnhs.Add(new KhuonMatAnh{HinhAnhId=photo.Id,ToaDoX=face.X,ToaDoY=face.Y,ChieuRongKhuonMat=face.Width,ChieuCaoKhuonMat=face.Height,VectorKhuonMat=FaceVectors.Encode(face.Vector),SoChieuVector=face.Vector.Length,TenModel=FaceVectors.Model,PhienBanModel=FaceVectors.Version,PhienBanQuyTrinh=FaceVectors.Pipeline,DiemChatLuong=face.Confidence});
                    current.SoKhuonMat=faces?.Count ?? 0;current.TrangThaiNhanDien=error==null?TrangThaiXuLy.HoanThanh:TrangThaiXuLy.ThatBai;
                    current.MaLoi=error==null?null:"FACE_SCAN";current.NoiDungLoi=error;current.NgayXuLy=DateTime.UtcNow;
                    job.TienDo=(int)(done*100L/Math.Max(1,photos.Count));
                },ct);
            }
            await ApplyAsync(job,owner,null,async _=>{
                job.TrangThai=TrangThaiCongViec.HoanThanh;job.TienDo=100;job.NgayHoanThanh=DateTime.UtcNow;
                job.NoiDungLoi=failures>0?$"Có {failures} ảnh quét lỗi. Có thể thử lại từng ảnh.":photos.Count==0?"Chưa có ảnh nhập xong để quét.":null;
                await Task.CompletedTask;
            },ct);
        }
        catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
        catch(Exception ex)
        {
            db.ChangeTracker.Clear();var message=ex is FaceException or PlanLimitException?ex.Message:"Không hoàn tất tác vụ nhận diện. Vui lòng thử lại sau.";
            await db.CongViecNens.Where(x=>x.Id==id && x.MaWorker==owner && x.TrangThai==TrangThaiCongViec.DangChay).ExecuteUpdateAsync(s=>s.SetProperty(x=>x.TrangThai,TrangThaiCongViec.ThatBai).SetProperty(x=>x.MaLoi,"FACE_SCAN").SetProperty(x=>x.NoiDungLoi,message).SetProperty(x=>x.MaWorker,(string?)null).SetProperty(x=>x.ThoiDiemHetHanKhoa,(DateTime?)null).SetProperty(x=>x.NgayHoanThanh,DateTime.UtcNow),ct);
        }
        return true;
    }
    private async Task ApplyAsync(CongViecNen job,string owner,HinhAnh? snapshot,Func<HinhAnh,Task> update,CancellationToken ct)
    {
        await using var tx=await db.Database.BeginTransactionAsync(IsolationLevel.Serializable,ct);await LockAsync(job.AlbumId,ct);
        await db.Entry(job).ReloadAsync(ct);
        var album=await db.Albums.SingleAsync(x=>x.Id==job.AlbumId,ct);await db.Entry(album).ReloadAsync(ct);
        if(job.MaWorker!=owner || job.TrangThai!=TrangThaiCongViec.DangChay || !PhotographerUi.ConHieuLuc(album))throw new FaceException("Tác vụ đã dừng hoặc album không còn hiệu lực.");
        if(snapshot!=null)
        {
            var current=await db.HinhAnhs.SingleAsync(x=>x.Id==snapshot.Id,ct);await db.Entry(current).ReloadAsync(ct);
            if(current.TrangThaiNhapAnh!=TrangThaiXuLy.HoanThanh || current.PhienBanNguon!=snapshot.PhienBanNguon || current.DuongDanAnhXemTruoc!=snapshot.DuongDanAnhXemTruoc)throw new FaceException("Nguồn ảnh đã thay đổi, cần quét lại sau đồng bộ.");
            await update(current);
        }
        else await update(new HinhAnh());
        await db.SaveChangesAsync(ct);
        album.TrangThai=await db.HinhAnhs.AnyAsync(x=>x.AlbumId==album.Id && (x.TrangThaiNhapAnh!=TrangThaiXuLy.HoanThanh || x.TrangThaiNhanDien!=TrangThaiXuLy.HoanThanh),ct)?TrangThaiAlbum.SanSangMotPhan:TrangThaiAlbum.SanSang;

        job.ThoiDiemHetHanKhoa=job.TrangThai==TrangThaiCongViec.DangChay?DateTime.UtcNow.AddMinutes(10):null;
        if(job.TrangThai!=TrangThaiCongViec.DangChay)job.MaWorker=null;
        await db.SaveChangesAsync(ct);await tx.CommitAsync(ct);db.ChangeTracker.Clear();db.Attach(job);
    }
    private async Task LockAsync(int albumId,CancellationToken ct)
    {
        if(db.Database.IsSqlServer())await db.Database.ExecuteSqlInterpolatedAsync($"DECLARE @r int; EXEC @r=sys.sp_getapplock @Resource={"photographer:album:"+albumId}, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=10000; IF @r<0 THROW 51000,'Album lock unavailable',1;",ct);
    }
}
public sealed class FaceIndexWorker(IServiceScopeFactory scopes,ILogger<FaceIndexWorker> logger):BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while(!ct.IsCancellationRequested)
        {
            try {using var scope=scopes.CreateScope();if(await scope.ServiceProvider.GetRequiredService<FaceIndexService>().ProcessNextAsync(ct))continue;}
            catch(OperationCanceledException)when(ct.IsCancellationRequested){break;}
            catch(Exception ex){logger.LogError(ex,"Không chạy được worker nhận diện khuôn mặt.");}
            await Task.Delay(1000,ct);
        }
    }
}


