using System.Globalization;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Services.Photographer;
using EventPhotoFinder.Services.FaceRecognition;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace EventPhotoFinder.Areas.Photographer.Controllers;
public sealed class KhuonMatController(UngDungDbContext db,FaceIndexService index,IFaceEngine engine,PhotographerAlbumService plans,Microsoft.Extensions.Options.IOptions<FaceRecognitionOptions> options):CoSoThoAnhController(db)
{
    [HttpGet] public async Task<IActionResult> Index(int albumId,CancellationToken ct)
    {
        var album=await LayAlbumAsync(albumId,ct);if(album==null)return NotFound();
        var model=new TimKhuonMatVM{Album=album,Nguong=options.Value.MatchThreshold};await FillAsync(model,ct);return View(model);
    }
    [HttpPost] public async Task<IActionResult> Quet(int albumId,CancellationToken ct)
    {
        if(await LayAlbumAsync(albumId,ct)==null)return NotFound();
        return await ThaoTacAsync(()=>index.QueueAsync(StudioId,albumId,ct),"Đã xếp hàng quét ảnh gốc. Tiến trình cập nhật tại chi tiết album.","Index","KhuonMat",new{albumId});
    }
    [HttpPost,RequestSizeLimit(202*1024*1024),RequestFormLimits(MultipartBodyLengthLimit=201*1024*1024,MemoryBufferThreshold=10*1024*1024)]
    public async Task<IActionResult> Tim(int albumId,TimKhuonMatVM model,IFormFile? selfie,string? nguong,CancellationToken ct)
    {
        var album=await LayAlbumAsync(albumId,ct);if(album==null)return NotFound();
        // Album and results always come from the server, never bind ownership or vectors from the request.
        ModelState.Remove(nameof(model.Album));model.Album=album;model.KetQua=new();model.DaTim=false;model.KhuonMatDaSoSanh=0;model.DiemGanNhat=null;
        if(!PhotographerUi.ConHieuLuc(album))ModelState.AddModelError("","Album đã hết hạn hoặc đang xóa.");
        var plan=await plans.ActivePlanAsync(StudioId,ct);if(plan?.GoiDichVu.ChoPhepTimKhuonMat!=true)ModelState.AddModelError("","Cần gói đang hoạt động có tìm khuôn mặt.");
        if(!model.DongY)ModelState.AddModelError("","Vui lòng xác nhận quyền sử dụng selfie để tìm ảnh.");
        // HTML number inputs submit a dot decimal regardless of Windows locale.
        ModelState.Remove(nameof(model.Nguong));
        model.Nguong = float.TryParse(nguong,NumberStyles.Float,CultureInfo.InvariantCulture,out var parsed) ? parsed : float.NaN;
        if(!float.IsFinite(model.Nguong) || model.Nguong<0.36f || model.Nguong>0.8f)ModelState.AddModelError(nameof(model.Nguong),"Ngưỡng không hợp lệ.");
        if(selfie==null || selfie.Length<=0 || selfie.Length>200L*1024*1024)ModelState.AddModelError("","Chọn selfie JPEG/PNG, tối đa 200 MB.");
        if(ModelState.IsValid)
        {
            try
            {
                await using var stream=selfie!.OpenReadStream();using var buffer=new MemoryStream();var chunk=new byte[32768];int n;
                while((n=await stream.ReadAsync(chunk,ct))>0){if(buffer.Length+n>200L*1024*1024)throw new FaceException("Selfie vượt giới hạn 200 MB.");await buffer.WriteAsync(chunk.AsMemory(0,n),ct);}
                var faces=await engine.AnalyzeBytesAsync(buffer.ToArray(),ct);
                if(faces.Count==0)throw new FaceException("Không thấy khuôn mặt rõ trong ảnh. Chọn ảnh rõ mặt, đủ sáng.");
                var scores=new Dictionary<int,float>();
                var candidates=Db.KhuonMatAnhs.AsNoTracking().Where(x=>x.HinhAnh.AlbumId==albumId && x.HinhAnh.Album.StudioId==StudioId && x.ConHieuLuc && x.HinhAnh.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh && x.HinhAnh.TrangThaiNhanDien==TrangThaiXuLy.HoanThanh && x.TenModel==FaceVectors.Model && x.PhienBanModel==FaceVectors.Version && x.PhienBanQuyTrinh==FaceVectors.Pipeline && x.SoChieuVector==128).Select(x=>new{x.HinhAnhId,x.VectorKhuonMat});
                await foreach(var candidate in candidates.AsAsyncEnumerable().WithCancellation(ct))
                {
                    var score=FaceVectors.BestCosine(faces,candidate.VectorKhuonMat);
                    if(score<=-1 || !float.IsFinite(score))continue;
                    model.KhuonMatDaSoSanh++;
                    model.DiemGanNhat=Math.Max(model.DiemGanNhat??-1,score);
                    if(score>=model.Nguong && (!scores.TryGetValue(candidate.HinhAnhId,out var previous)||score>previous))scores[candidate.HinhAnhId]=score;
                }
                var best=scores.OrderByDescending(x=>x.Value).Take(100).ToArray();var ids=best.Select(x=>x.Key).ToArray();
                var photos=await Db.HinhAnhs.AsNoTracking().Where(x=>x.AlbumId==albumId && ids.Contains(x.Id)).ToDictionaryAsync(x=>x.Id,ct);
                model.KetQua=best.Where(x=>photos.ContainsKey(x.Key)).Select(x=>new AnhKhopVM(photos[x.Key],x.Value)).ToList();model.DaTim=true;
                if(!await Db.Albums.AsNoTracking().AnyAsync(x=>x.Id==albumId && x.StudioId==StudioId && x.NgayHetHan>DateTime.UtcNow && x.TrangThai!=TrangThaiAlbum.DangXoa && x.TrangThai!=TrangThaiAlbum.HetHan,ct))return NotFound();
            }
            catch(FaceException ex){ModelState.AddModelError("",ex.Message);}
        }
        await FillAsync(model,ct);return View("Index",model);
    }
    private async Task FillAsync(TimKhuonMatVM model,CancellationToken ct)
    {
        model.ModelSanSang=engine.Ready;
        model.AnhTrongAlbum=model.DaTim ? new() : await Db.HinhAnhs.AsNoTracking().Where(x=>x.AlbumId==model.Album.Id && x.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh).OrderBy(x=>x.Id).Take(48).ToListAsync(ct);
        model.TongAnh=await Db.HinhAnhs.CountAsync(x=>x.AlbumId==model.Album.Id,ct);
        model.AnhDaQuet=await Db.HinhAnhs.CountAsync(x=>x.AlbumId==model.Album.Id && x.TrangThaiNhanDien==TrangThaiXuLy.HoanThanh,ct);
        model.TongKhuonMat=await Db.KhuonMatAnhs.CountAsync(x=>x.HinhAnh.AlbumId==model.Album.Id && x.ConHieuLuc && x.TenModel==FaceVectors.Model && x.PhienBanModel==FaceVectors.Version && x.PhienBanQuyTrinh==FaceVectors.Pipeline,ct);
    }
}



