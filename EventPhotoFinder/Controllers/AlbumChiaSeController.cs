using System.Globalization;
using EventPhotoFinder.Areas.Photographer.ViewModels;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Sharing;
using EventPhotoFinder.Services.Photographer;
using EventPhotoFinder.Services.GoogleDrive;
using EventPhotoFinder.Services.FaceRecognition;
using EventPhotoFinder.Services.Downloads;
using EventPhotoFinder.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
namespace EventPhotoFinder.Controllers;
[AllowAnonymous,AutoValidateAntiforgeryToken,Route("a/{token}")]
public sealed class AlbumChiaSeController(UngDungDbContext db,SharedAlbumAccess access,PrivatePhotoStorage storage,DriveOriginalService originals,IFaceEngine engine,PhotographerAlbumService plans,IOptions<FaceRecognitionOptions> options,DisplayPhotoService display):Controller
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        Response.Headers.CacheControl="no-store";Response.Headers["Referrer-Policy"]="no-referrer";Response.Headers["X-Content-Type-Options"]="nosniff";Response.Headers["X-Robots-Tag"]="noindex, nofollow";
    }
    private IActionResult Unavailable(){Response.StatusCode=404;return View("Index",new SharedAlbumVM());}
    [HttpGet("")] public async Task<IActionResult> Index(string token,int page=1,bool all=false,bool filtered=false,CancellationToken ct=default)
    {
        var album=await access.FindAsync(token,ct);if(album==null)return Unavailable();
        var grant=access.Access(HttpContext,album);
        if(grant!=null && (all || (album.ChoPhepXemTatCaAnh && !filtered && grant.Filtered))){grant=access.Create(album);access.Write(HttpContext,album,token,grant);}
        return View(await BuildAsync(album,token,grant,page,null,ct));
    }
    [HttpPost("mo-khoa"),EnableRateLimiting("visitor-actions")]
    public async Task<IActionResult> Unlock(string token,string? password,CancellationToken ct)
    {
        var album=await access.FindAsync(token,ct);if(album==null)return Unavailable();
        if(!string.IsNullOrEmpty(album.MatKhauAlbumMaHoa) && (string.IsNullOrEmpty(password) || password.Length>200 || new PasswordHasher<Album>().VerifyHashedPassword(album,album.MatKhauAlbumMaHoa,password)==PasswordVerificationResult.Failed))
            return View("Index",await BuildAsync(album,token,null,1,"Mật khẩu chưa đúng. Vui lòng thử lại.",ct));
        access.Write(HttpContext,album,token,access.Create(album));return RedirectToAction(nameof(Index),new{token});
    }
    [HttpPost("loc"),EnableRateLimiting("visitor-actions"),RequestSizeLimit(22*1024*1024),RequestFormLimits(MultipartBodyLengthLimit=21*1024*1024,MemoryBufferThreshold=21*1024*1024)]
    public async Task<IActionResult> Filter(string token,IFormFile? selfie,bool dongY,CancellationToken ct)
    {
        var album=await access.FindAsync(token,ct);if(album==null)return Unavailable();
        var grant=access.Access(HttpContext,album);if(grant==null)return RedirectToAction(nameof(Index),new{token});
        string? error=null;
        try{
            if(!dongY)throw new FaceException("Vui lòng xác nhận quyền sử dụng ảnh khuôn mặt.");
            if((await plans.ActivePlanAsync(album.StudioId,ct))?.GoiDichVu.ChoPhepTimKhuonMat!=true)throw new FaceException("Album hiện chưa hỗ trợ tìm ảnh bằng khuôn mặt.");
            if(selfie==null || selfie.Length<=0 || selfie.Length>20L*1024*1024)throw new FaceException("Chọn ảnh JPEG/PNG, tối đa 20 MB.");
            using var analysis=await SelfieAnalysis.CreateAsync(selfie,engine,ct,()=>plans.Quotas.ConsumeFaceAsync(album.StudioId,false,ct));
            var faces=analysis.Faces;
            if(faces.Count==0)throw new FaceException("Chưa tìm thấy mặt rõ nét. Hãy chọn ảnh đủ sáng, giữ đủ trán và cằm.");
            var scores=new Dictionary<int,float>();
            var candidates=db.KhuonMatAnhs.AsNoTracking().Where(f=>f.HinhAnh.AlbumId==album.Id && f.ConHieuLuc && f.HinhAnh.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh && f.HinhAnh.TrangThaiNhanDien==TrangThaiXuLy.HoanThanh && f.TenModel==FaceVectors.Model && f.PhienBanModel==FaceVectors.Version && f.PhienBanQuyTrinh==FaceVectors.Pipeline && f.SoChieuVector==128).Select(f=>new{f.HinhAnhId,f.VectorKhuonMat});
            var threshold=Math.Clamp(options.Value.MatchThreshold,.36f,.8f);
            await foreach(var candidate in candidates.AsAsyncEnumerable().WithCancellation(ct)){
                var score=FaceVectors.BestCosine(faces,candidate.VectorKhuonMat);
                if(score>=threshold && (!scores.TryGetValue(candidate.HinhAnhId,out var old)||score>old))scores[candidate.HinhAnhId]=score;
            }
            var fresh=await access.FindAsync(token,ct);if(fresh==null || SharedAlbumAccess.Revision(fresh)!=grant.Revision)return Unavailable();
            if(fresh.NgayCapNhat!=album.NgayCapNhat)throw new FaceException("Album đã thay đổi trong lúc lọc. Vui lòng thử lại.");
            grant=access.Create(fresh,scores.OrderByDescending(s=>s.Value).ThenBy(s=>s.Key).Select(s=>s.Key).ToArray(),true);
            access.Write(HttpContext,fresh,token,grant);return RedirectToAction(nameof(Index),new{token,filtered=true});
        }catch(Exception ex)when(ex is FaceException or PlanLimitException){error=ex.Message;}
        return View("Index",await BuildAsync(album,token,grant,1,error,ct));
    }
    [HttpPost("xoa-ket-qua")]
    public async Task<IActionResult> Forget(string token,CancellationToken ct)
    {
        var album=await access.FindAsync(token,ct);if(album==null)return Unavailable();
        var grant=access.Access(HttpContext,album);if(grant==null)return RedirectToAction(nameof(Index),new{token});
        access.Write(HttpContext,album,token,access.Create(album));
        return RedirectToAction(nameof(Index),new{token});
    }
    private async Task<SharedAlbumVM> BuildAsync(Album album,string token,AlbumAccess? grant,int page,string? error,CancellationToken ct,bool includeFaceReady=true)
    {
        var model=new SharedAlbumVM{Album=album,Token=token,Locked=grant==null,Filtered=grant?.Filtered==true,Error=error ?? (grant?.ResultsExpired==true ? "Kết quả lọc đã hết hạn hoặc album đã thay đổi. Vui lòng chọn ảnh khuôn mặt và lọc lại." : null)};
        if(grant==null)return model;
        if (album.AnhBiaId is int coverId && SharedAlbumAccess.CanView(album, grant, coverId))
            model.CoverPhoto = await db.HinhAnhs.AsNoTracking().SingleOrDefaultAsync(p => p.Id == coverId && p.AlbumId == album.Id && p.TrangThaiNhapAnh == TrangThaiXuLy.HoanThanh && p.DuongDanAnhNho != null, ct);
        model.FaceReady=includeFaceReady && engine.Ready && (await plans.ActivePlanAsync(album.StudioId,ct))?.GoiDichVu.ChoPhepTimKhuonMat==true;
        model.FaceIndexed=model.FaceReady && await db.KhuonMatAnhs.AsNoTracking().AnyAsync(f=>f.HinhAnh.AlbumId==album.Id && f.ConHieuLuc && f.HinhAnh.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh && f.HinhAnh.TrangThaiNhanDien==TrangThaiXuLy.HoanThanh && f.TenModel==FaceVectors.Model && f.PhienBanModel==FaceVectors.Version && f.PhienBanQuyTrinh==FaceVectors.Pipeline && f.SoChieuVector==128,ct);
        var query=db.HinhAnhs.AsNoTracking().Where(p=>p.AlbumId==album.Id && (p.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh || p.DuongDanAnhNho!=null && (p.TrangThaiNhapAnh==TrangThaiXuLy.ChoXuLy || p.TrangThaiNhapAnh==TrangThaiXuLy.DangXuLy)));
        if(!album.ChoPhepXemTatCaAnh || grant.Filtered)query=query.Where(p=>grant.PhotoIds.Contains(p.Id));
        var stats=await query.GroupBy(p=>p.AlbumId).Select(g=>new{total=g.Count(),completed=g.Count(p=>p.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh)}).SingleOrDefaultAsync(ct);
        model.Total=stats?.total??0;model.Completed=stats?.completed??0;model.Page=Math.Clamp(page,1,model.Pages);
        model.Pending=await db.CongViecNens.AnyAsync(j=>j.AlbumId==album.Id && (j.LoaiCongViec==LoaiCongViec.NhapAnhTuDrive || j.LoaiCongViec==LoaiCongViec.DongBoDrive) && (j.TrangThai==TrangThaiCongViec.ChoXuLy || j.TrangThai==TrangThaiCongViec.DangChay),ct);
        if(grant.Filtered) {
            // IDs are in match-score order. Fetch only entities for the requested page.
            var valid=(await query.Select(p=>p.Id).ToListAsync(ct)).ToHashSet();
            var selected=grant.PhotoIds.Where(valid.Contains).Skip((model.Page-1)*48).Take(48).ToArray();
            var photos=await query.Where(p=>selected.Contains(p.Id)).ToDictionaryAsync(p=>p.Id,ct);
            model.Photos=selected.Where(photos.ContainsKey).Select(id=>photos[id]).ToList();
        } else model.Photos=await query.OrderBy(p=>p.Id).Skip((model.Page-1)*48).Take(48).ToListAsync(ct);
        return model;
    }
    [HttpGet("tien-do")]
    public async Task<IActionResult> Progress(string token,bool filtered=false,int page=1,CancellationToken ct=default)
    {
        var album=await access.FindAsync(token,ct);if(album==null)return NotFound();
        var grant=access.Access(HttpContext,album);if(grant==null)return NotFound();
        if(album.ChoPhepXemTatCaAnh && !filtered)grant=access.Create(album);
        var model=await BuildAsync(album,token,grant,page,null,ct,false);
        return Json(new{total=model.Total,completed=model.Completed,pending=model.Pending, pages=model.Pages,
            anh=model.Photos.Select(p=>new { id=p.Id,ten=p.TenTepGoc,width=p.ChieuRong,height=p.ChieuCao,
                url=Url.Action("Photo",new{token,id=p.Id,nho=true,v=PhotographerUi.PhotoRevision(p.DuongDanAnhNho)}),
                xemUrl=Url.Action("Photo",new{token,id=p.Id,v=PhotographerUi.PhotoRevision(p.DuongDanAnhNho)}),
                gocUrl=Url.Action("Photo",new{token,id=p.Id,taiVe=true}),
                gocSanSang=p.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh,chonBia=false,
                taiAnh=album.ChoPhepTaiAnh,size=p.KichThuocTep,trangThai=PhotographerUi.Ten(p.TrangThaiNhapAnh) })});
    }
    [HttpGet("anh/{id:int}")]
    public async Task<IActionResult> Photo(string token,int id,bool nho=false,bool taiVe=false,CancellationToken ct=default)
    {
        var album=await access.FindAsync(token,ct);if(album==null)return NotFound();
        var grant=access.Access(HttpContext,album);if(grant==null || !SharedAlbumAccess.CanView(album,grant,id) || (taiVe && !album.ChoPhepTaiAnh))return NotFound();
        var photo=await db.HinhAnhs.AsNoTracking().SingleOrDefaultAsync(p=>p.Id==id && p.AlbumId==album.Id && (p.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh || p.DuongDanAnhNho!=null && (p.TrangThaiNhapAnh==TrangThaiXuLy.ChoXuLy || p.TrangThaiNhapAnh==TrangThaiXuLy.DangXuLy)),ct);if(photo==null || (taiVe && photo.TrangThaiNhapAnh!=TrangThaiXuLy.HoanThanh))return NotFound();

        string? url;string? path;
        try{
            var relative = taiVe ? null : await display.GetRelativeAsync(photo,nho,ct);
            url=taiVe?await originals.GetRemoteUrlAsync(photo,photo.TenTepGoc,ct):await storage.GetRemoteUrlAsync(relative,null,ct);
            path=url!=null?null:taiVe?await originals.GetPathAsync(photo,ct):await storage.GetLocalPathAsync(relative,ct);
        }catch(DriveException){return StatusCode(502,"Chưa tải được ảnh. Vui lòng thử lại.");}
        var fresh=await access.FindAsync(token,ct);if(fresh==null || SharedAlbumAccess.Revision(fresh)!=grant.Revision || grant.SourceUpdated!=null && fresh.NgayCapNhat!=grant.SourceUpdated)return NotFound();
        if(url!=null)return Redirect(url);
        if(path==null || !System.IO.File.Exists(path))return NotFound();
        var mime=Path.GetExtension(path).ToLowerInvariant() switch{".png"=>"image/png",".webp"=>"image/webp",_=>"image/jpeg"};
        var result=PhysicalFile(path,mime);if(taiVe)result.FileDownloadName=Path.GetFileName(photo.TenTepGoc.Replace('\\','/'));return result;
    }
    [HttpPost("tai-anh"),RequestSizeLimit(64*1024)]
    public async Task<IActionResult> Download(string token,int[]? hinhAnhIds,CancellationToken ct)
    {
        var album=await access.FindAsync(token,ct);if(album==null || !album.ChoPhepTaiAnh)return NotFound();
        var grant=access.Access(HttpContext,album);if(grant==null)return NotFound();
        var ids=(hinhAnhIds??Array.Empty<int>()).Distinct().ToArray();if(ids.Length==0 || ids.Length>25)return BadRequest("Chọn từ 1 đến 25 ảnh.");
        if(ids.Any(id=>!SharedAlbumAccess.CanView(album,grant,id)))return NotFound();
        var photos=await db.HinhAnhs.AsNoTracking().Where(p=>p.AlbumId==album.Id && ids.Contains(p.Id) && p.TrangThaiNhapAnh==TrangThaiXuLy.HoanThanh).ToListAsync(ct);
        if(photos.Count!=ids.Length)return NotFound();if(photos.Sum(p=>p.KichThuocTep)>500L*1024*1024)return BadRequest("Tổng dung lượng vượt 500 MB. Hãy chọn ít ảnh hơn.");
        return new SelectedPhotoZipResult(photos,album.Id,album.StudioId,db,originals,async()=>{var current=await access.FindAsync(token,ct);return current!=null && grant.Expires>DateTime.UtcNow && current.ChoPhepTaiAnh && SharedAlbumAccess.Revision(current)==grant.Revision && (grant.SourceUpdated==null || current.NgayCapNhat==grant.SourceUpdated);});
    }
}
