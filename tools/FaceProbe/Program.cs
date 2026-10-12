using EventPhotoFinder.Services.GoogleDrive;
using EventPhotoFinder.Services.Photographer;
using EventPhotoFinder.Services.Storage;
using EventPhotoFinder.Options;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using EventPhotoFinder.Services.FaceRecognition;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using OpenCvSharp;
using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.DataProtection;
using System.Security.Claims;
using EventPhotoFinder.Areas.Photographer.Controllers;
using EventPhotoFinder.Areas.Photographer.ViewModels;
var root=Path.GetFullPath(args[0]);
using var engine=new OpenCvFaceEngine(new ProbeEnvironment{ContentRootPath=root},Options.Create(new FaceRecognitionOptions()));
if(args.Length>=2 && args[1]!="--album")
{
    var clock=Stopwatch.StartNew();var faces=await engine.AnalyzeFileAsync(args[1],true,default);
    Console.WriteLine($"Detected {faces.Count} faces in {clock.Elapsed.TotalSeconds:0.00}s");
    using var image=Cv2.ImRead(args[1]);
    foreach(var face in faces.OrderByDescending(f=>f.Width*f.Height).Take(8))
    {
        var x=Math.Max(0,(int)(face.X-face.Width*.2));var y=Math.Max(0,(int)(face.Y-face.Height*.2));
        using var crop=new Mat(image,new Rect(x,y,Math.Min(image.Width-x,(int)(face.Width*1.4)),Math.Min(image.Height-y,(int)(face.Height*1.4))));
        var query=await engine.AnalyzeBytesAsync(crop.ToBytes(".png"),default);
        Console.WriteLine(query.Count==1?$"Same-face cosine={FaceVectors.Cosine(query[0].Vector,FaceVectors.Encode(face.Vector)):0.000}":$"Crop detected={query.Count}");
    }
    return;
}
if(args.Length<3 || !int.TryParse(args[2],out var albumId))throw new ArgumentException("Use ROOT IMAGE_PATH or ROOT --album ID [--small]");
var small=args.Contains("--small");
var config=new Microsoft.Extensions.Configuration.ConfigurationBuilder().AddJsonFile(Path.Combine(root,"appsettings.json")).AddUserSecrets<EventPhotoFinder.Models.Album>().Build();
var dbOptions=new Microsoft.EntityFrameworkCore.DbContextOptionsBuilder<EventPhotoFinder.Data.UngDungDbContext>().UseSqlServer(config.GetConnectionString("DefaultConnection")).Options;
await using var db=new EventPhotoFinder.Data.UngDungDbContext(dbOptions);
var rows=await db.KhuonMatAnhs.AsNoTracking().Include(x=>x.HinhAnh).Where(x=>x.ConHieuLuc && x.HinhAnh.AlbumId==albumId && x.TenModel==FaceVectors.Model && x.PhienBanModel==FaceVectors.Version && x.PhienBanQuyTrinh==FaceVectors.Pipeline && x.HinhAnh.TrangThaiNhapAnh==EventPhotoFinder.Models.Enums.TrangThaiXuLy.HoanThanh && x.HinhAnh.TrangThaiNhanDien==EventPhotoFinder.Models.Enums.TrangThaiXuLy.HoanThanh).ToListAsync();
using var remote=new R2PhotoStore(Options.Create(config.GetSection("R2").Get<R2Options>()!));
var privateStorage=new PrivatePhotoStorage(new ProbeEnvironment{ContentRootPath=root},Options.Create(new PhotographerOptions()),NullLogger<PrivatePhotoStorage>.Instance,remote);
using var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false});
var originals=new DriveOriginalService(new GoogleDriveClient(http,Options.Create(config.GetSection("GoogleDrive").Get<GoogleDriveOptions>()!)),privateStorage);
var controllerChecked=false;
var groups=rows.GroupBy(x=>x.HinhAnhId).Take(3);var tested=0;var matched=0;
Console.WriteLine($"Eligible vectors={rows.Count}; photos={rows.Select(x=>x.HinhAnhId).Distinct().Count()}");
foreach(var group in groups)
{
    var photo=group.First().HinhAnh;
    var path=Path.Combine(root,"App_Data",photo.DuongDanAnhXemTruoc!.Replace('/',Path.DirectorySeparatorChar));
    var hadLocal=File.Exists(path);path=await originals.GetPathAsync(photo,default);
    using var image=Cv2.ImRead(path);
    foreach(var known in (small?group.OrderBy(x=>x.ChieuRongKhuonMat*x.ChieuCaoKhuonMat):group.OrderByDescending(x=>x.ChieuRongKhuonMat*x.ChieuCaoKhuonMat)).Take(8))
    {
        var x=Math.Max(0,(int)(known.ToaDoX-known.ChieuRongKhuonMat*0.2));var y=Math.Max(0,(int)(known.ToaDoY-known.ChieuCaoKhuonMat*0.2));
        var width=Math.Min(image.Width-x,(int)(known.ChieuRongKhuonMat*1.4));var height=Math.Min(image.Height-y,(int)(known.ChieuCaoKhuonMat*1.4));
        if(width<=0 || height<=0)continue;
        using var crop=new Mat(image,new Rect(x,y,width,height));using var scaled=new Mat();
        Cv2.Resize(crop,scaled,new Size(Math.Max(1,width/2),Math.Max(1,height/2)),0,0,InterpolationFlags.Area);
        var bytes=(small?scaled:crop).ToBytes(".png");
        var query=await engine.AnalyzeBytesAsync(bytes,default);tested++;
        if(query.Count!=1){Console.WriteLine($"Crop {tested}: detected={query.Count}");continue;}
        var exact=FaceVectors.Cosine(query[0].Vector,known.VectorKhuonMat);
        if(!controllerChecked && exact>=.45f)
        {
            controllerChecked=true;
            var studioId=await db.Albums.Where(x=>x.Id==albumId).Select(x=>x.StudioId).SingleAsync();
            var studio=await db.Studios.AsNoTracking().Include(x=>x.NguoiDung).SingleAsync(x=>x.Id==studioId);
            var plans=new PhotographerAlbumService(db,new ShareLinkService(new EphemeralDataProtectionProvider(),Options.Create(new PhotographerOptions())));
            var controller=new KhuonMatController(db,new FaceIndexService(db,originals,engine,plans),engine,plans,Options.Create(new FaceRecognitionOptions()));
            var context=new DefaultHttpContext();context.User=new ClaimsPrincipal(new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,studio.NguoiDungId.ToString()),new Claim("AuthVersion",studio.NguoiDung.PhienBanXacThuc.ToString())},"Probe"));
            var actionContext=new ActionContext(context,new RouteData(),new Microsoft.AspNetCore.Mvc.Controllers.ControllerActionDescriptor());controller.ControllerContext=new ControllerContext(actionContext);
            using var upload=new MemoryStream(bytes);
            await controller.OnActionExecutionAsync(new ActionExecutingContext(actionContext,new List<IFilterMetadata>(),new Dictionary<string,object?>(),controller),async ()=>{
                var result=await controller.Tim(albumId,new TimKhuonMatVM{DongY=true},new FormFile(upload,0,bytes.Length,"selfie","crop.png"),"0.45",default);
                if(result is ViewResult view && view.Model is TimKhuonMatVM model)Console.WriteLine($"Controller: compared={model.KhuonMatDaSoSanh}, results={model.KetQua.Count}, nearest={model.DiemGanNhat:0.000}, validation={string.Join(" | ",controller.ModelState.Values.SelectMany(v=>v.Errors).Select(e=>e.ErrorMessage))}");
                else Console.WriteLine($"Controller result={result.GetType().Name}");
                return new ActionExecutedContext(actionContext,new List<IFilterMetadata>(),controller){Result=result};
            });
        }
        var best=rows.Max(f=>FaceVectors.Cosine(query[0].Vector,f.VectorKhuonMat));
        if(exact>=0.45f)matched++;
        Console.WriteLine($"Crop {tested}: stored same-face cosine={exact:0.000}; best database cosine={best:0.000}; match={exact>=0.45f}");
    }
    image.Dispose();
    if(!hadLocal)originals.ReleaseLocalPath(path);
}
Console.WriteLine($"Known crop matches: {matched}/{tested}");
sealed class ProbeEnvironment:IWebHostEnvironment
{
 public string ApplicationName{get;set;}="FaceProbe";public string EnvironmentName{get;set;}="Testing";
 public string ContentRootPath{get;set;}="";public IFileProvider ContentRootFileProvider{get;set;}=new NullFileProvider();
 public string WebRootPath{get;set;}="";public IFileProvider WebRootFileProvider{get;set;}=new NullFileProvider();
}


