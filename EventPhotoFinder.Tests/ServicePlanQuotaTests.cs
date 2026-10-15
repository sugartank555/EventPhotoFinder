using System.Net;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.Photographer;
using EventPhotoFinder.Services.FaceRecognition;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    private async Task ConfigurePlanAsync(Action<GoiDichVu> configure,bool capture=true)
    {
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var p=await db.GoiDichVus.SingleAsync();configure(p);
        if(capture)(await db.DangKyGois.SingleAsync()).CauHinhGoi=PlanSnapshot.Capture(p);
        await db.SaveChangesAsync();
    }

    [Fact]
    public async Task CapturedTermsSurviveCatalogEditsAndWithdrawal()
    {
        await ConfigurePlanAsync(p=>{p.GiaDichVu=123000;p.SoAlbumHoatDongToiDa=2;p.SoLuotTimKhuonMatMoiThang=5;});
        await ConfigurePlanAsync(p=>{p.GiaDichVu=999000;p.SoAlbumHoatDongToiDa=99;p.DangHoatDong=false;},false);
        using var scope=_server.Services.CreateScope();
        var plan=await scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>().ActivePlanAsync(_studioA,default);
        Assert.NotNull(plan);Assert.Equal(123000,plan.GoiDichVu.GiaDichVu);Assert.Equal(2,plan.GoiDichVu.SoAlbumHoatDongToiDa);
    }

    [Fact]
    public async Task ActiveAlbumLimitBlocksCreationUntilAnExistingAlbumExpires()
    {
        await ConfigurePlanAsync(p=>p.SoAlbumHoatDongToiDa=1);
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var service=scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>();
        await Assert.ThrowsAsync<PhotographerException>(()=>service.CreateAsync(_studioA,ValidForm(),default));
        (await db.Albums.SingleAsync(x=>x.Id==_albumA)).NgayHetHan=DateTime.UtcNow.AddMinutes(-1);await db.SaveChangesAsync();
        Assert.True(await service.CreateAsync(_studioA,ValidForm(),default)>0);
    }

    [Fact]
    public async Task SearchAndScanCountersAreSeparateAndDoNotResetOnUpgrade()
    {
        await ConfigurePlanAsync(p=>{p.SoLuotTimKhuonMatMoiThang=1;p.SoAnhQuetKhuonMatMoiThang=2;});
        using(var scope=_server.Services.CreateScope()){
            var q=scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>().Quotas;
            await q.ConsumeFaceAsync(_studioA,false,default);
            await Assert.ThrowsAsync<PlanLimitException>(()=>q.ConsumeFaceAsync(_studioA,false,default));
            await q.ConsumeFaceAsync(_studioA,true,default);await q.ConsumeFaceAsync(_studioA,true,default);
            await Assert.ThrowsAsync<PlanLimitException>(()=>q.ConsumeFaceAsync(_studioA,true,default));
        }
        await ConfigurePlanAsync(p=>p.SoLuotTimKhuonMatMoiThang=2);
        using(var scope=_server.Services.CreateScope()){
            var q=scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>().Quotas;await q.ConsumeFaceAsync(_studioA,false,default);
            var usage=await q.UsageAsync(_studioA,default);Assert.Equal(2,usage.SoLuotTim);Assert.Equal(2,usage.SoAnhQuet);
            await Assert.ThrowsAsync<PlanLimitException>(()=>q.ConsumeFaceAsync(_studioA,false,default));
        }
    }

    [Fact]
    public async Task PublicSearchQuotaRejectsBeforeInferenceAndDoesNotGrantPhotos()
    {
        await ConfigurePlanAsync(p=>p.SoLuotTimKhuonMatMoiThang=0);
        var path=await PrepareSharedAsync(all:false);
        var response=await SharedPostAsync(path,"loc",new(){["dongY"]="true"},selfie:true);
        Assert.Contains("Đã hết lượt tìm",WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Equal(0,_server.Services.GetRequiredService<TestFaceEngine>().Calls);
        Assert.Equal(HttpStatusCode.NotFound,(await _client.GetAsync(path+"/anh/"+_photoA)).StatusCode);
    }

    [Fact]
    public async Task ScanQuotaStopsWorkerBeforeInference()
    {
        await ConfigurePlanAsync(p=>p.SoAnhQuetKhuonMatMoiThang=1);
        await PrepareSharedAsync();
        using var scope=_server.Services.CreateScope();var scan=scope.ServiceProvider.GetRequiredService<FaceIndexService>();
        await scan.QueueAsync(_studioA,_albumA,default);
        await ConfigurePlanAsync(p=>p.SoAnhQuetKhuonMatMoiThang=0);
        await scan.ProcessNextAsync(default);
        Assert.Equal(0,_server.Services.GetRequiredService<TestFaceEngine>().Calls);
        var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();var job=await db.CongViecNens.AsNoTracking().SingleAsync();
        Assert.Equal(TrangThaiCongViec.ThatBai,job.TrangThai);Assert.Contains("hạn mức quét",job.NoiDungLoi);
    }

    [Fact]
    public async Task StorageReservesBytesBeforeWriteAndReleasesOnlyAfterDeletion()
    {
        await ConfigurePlanAsync(p=>p.DungLuongToiDaBytes=100);
        using var scope=_server.Services.CreateScope();var q=scope.ServiceProvider.GetRequiredService<StorageQuotaService>();
        var a=$"albums/{_albumA}/original.jpg";var b=$"albums/{_albumA}/preview.jpg";
        var lease=await q.ReserveAsync(a,80,default);Assert.Equal(80,await q.UsedAsync(_studioA,default));
        await Assert.ThrowsAsync<PlanLimitException>(()=>q.ReserveAsync(b,21,default));
        await q.CompleteAsync(lease,default);
        await q.CompleteAsync(await q.ReserveAsync(b,20,default),default);Assert.Equal(100,await q.UsedAsync(_studioA,default));
        await q.CompleteAsync(await q.ReserveAsync(a,60,default),default);Assert.Equal(80,await q.UsedAsync(_studioA,default));
        await q.RemoveAsync(b,null,default);Assert.Equal(60,await q.UsedAsync(_studioA,default));
    }

    [Fact]
    public async Task OldFilesMustBeReconciledAndAllVariantsAndLogoCountOnce()
    {
        await ConfigurePlanAsync(p=>p.DungLuongToiDaBytes=100);
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        (await db.Studios.SingleAsync(x=>x.Id==_studioA)).DaDoiSoatDungLuong=false;await db.SaveChangesAsync();
        var q=scope.ServiceProvider.GetRequiredService<StorageQuotaService>();var storage=scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>();
        await Assert.ThrowsAsync<PlanLimitException>(()=>q.ReserveAsync($"albums/{_albumA}/new.jpg",1,default));
        foreach(var relative in new[]{$"albums/{_albumA}/original.jpg",$"albums/{_albumA}/original.jpg-detail-v2.jpg",$"albums/{_albumA}/grid.jpg",$"logos/{_studioA}/logo.png"}){
            var path=storage.Resolve(relative)!;Directory.CreateDirectory(Path.GetDirectoryName(path)!);await File.WriteAllBytesAsync(path,new byte[20]);
        }
        Assert.Equal(80,await q.ReconcileAsync(_studioA,storage,default));
        Assert.Equal(80,await q.ReconcileAsync(_studioA,storage,default));
        await Assert.ThrowsAsync<PlanLimitException>(()=>q.ReserveAsync($"albums/{_albumA}/too-large.jpg",21,default));
    }

    [Fact]
    public async Task StorageWritesCannotBypassQuotaAndCleanupFreesCapacity()
    {
        await ConfigurePlanAsync(p=>p.DungLuongToiDaBytes=10);
        using var scope=_server.Services.CreateScope();var storage=scope.ServiceProvider.GetRequiredService<PrivatePhotoStorage>();
        var remote=_server.Services.GetRequiredService<TestRemotePhotos>();remote.Enabled=true;
        var path=$"albums/{_albumA}/one.jpg";await storage.WriteAsync(path,new byte[10],default);
        await Assert.ThrowsAsync<PlanLimitException>(()=>storage.WriteAsync($"albums/{_albumA}/two.jpg",new byte[1],default));
        Assert.Single(remote.Objects);await storage.DeleteAsync(path);
        await storage.WriteAsync($"albums/{_albumA}/two.jpg",new byte[1],default);
        Assert.Equal(1,await scope.ServiceProvider.GetRequiredService<StorageQuotaService>().UsedAsync(_studioA,default));
    }

    [Fact]
    public async Task AdminPlanFormPersistsPricesAndQuotasAndCatalogDisplaysThem()
    {
        _client.DefaultRequestHeaders.Add("X-TestAdmin","true");
        var result=await SharedPostAsync("/Admin/GoiDichVu/TaoMoi","",new(){["TenGoi"]="Published paid plan",["GiaDichVu"]="125000",["SoNgayHieuLuc"]="90",["DungLuongToiDaGiB"]="2.5",["SoAlbumHoatDongToiDa"]="4",["SoAnhQuetKhuonMatMoiThang"]="1500",["SoLuotTimKhuonMatMoiThang"]="600",["SoAlbumToiDaMoiThang"]="3",["SoAnhToiDaMoiAlbum"]="500",["SoNgayLuuToiDa"]="30",["ChoPhepTimKhuonMat"]="true",["DangHoatDong"]="true"});
        Assert.Equal(HttpStatusCode.Redirect,result.StatusCode);
        using(var scope=_server.Services.CreateScope()){
            var p=await scope.ServiceProvider.GetRequiredService<UngDungDbContext>().GoiDichVus.SingleAsync(x=>x.TenGoi=="Published paid plan");
            Assert.Equal(2684354560L,p.DungLuongToiDaBytes);Assert.Equal(125000,p.GiaDichVu);Assert.Equal(90,p.SoNgayHieuLuc);
        }
        _client.DefaultRequestHeaders.Remove("X-TestAdmin");_client.DefaultRequestHeaders.Add("X-Anonymous","true");
        var html=WebUtility.HtmlDecode(await _client.GetStringAsync("/"));
        Assert.Contains("125.000 ₫",html);Assert.Contains("90 ngày sử dụng",html);Assert.Contains("2,5 GiB",html);Assert.Contains("1.500",html);Assert.Contains("600",html);
    }

    [Fact]
    public async Task AssigningPackageUsesDurationAndCapturesTerms()
    {
        int id;using(var scope=_server.Services.CreateScope()){
            var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();var p=await db.GoiDichVus.SingleAsync();p.SoNgayHieuLuc=45;p.GiaDichVu=300000;id=p.Id;await db.SaveChangesAsync();
        }
        _client.DefaultRequestHeaders.Add("X-TestAdmin","true");
        var start=DateTime.UtcNow.AddDays(100).Date;
        var response=await SharedPostAsync("/Admin/DangKyGoi/GanGoi","",new(){["StudioId"]=_studioA.ToString(),["GoiDichVuId"]=id.ToString(),["NgayBatDau"]=start.ToString("yyyy-MM-ddTHH:mm")});
        Assert.Equal(HttpStatusCode.Redirect,response.StatusCode);
        using var verify=_server.Services.CreateScope();var db2=verify.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var sub=await db2.DangKyGois.Include(x=>x.GoiDichVu).SingleAsync(x=>x.NgayBatDau==start);
        Assert.Equal(start.AddDays(45),sub.NgayHetHan);Assert.NotNull(sub.CauHinhGoi);Assert.Equal(300000,PlanSnapshot.Effective(sub).GiaDichVu);
    }

    [Fact]
    public async Task PreviousMonthUsageDoesNotUseCurrentAllowance()
    {
        await ConfigurePlanAsync(p=>p.SoLuotTimKhuonMatMoiThang=1);
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        db.SuDungGoiThangs.Add(new(){StudioId=_studioA,Thang=EventPhotoFinder.Areas.Photographer.ViewModels.PhotographerUi.DauThangUtc.AddMonths(-1),SoLuotTim=999});await db.SaveChangesAsync();
        var q=scope.ServiceProvider.GetRequiredService<PhotographerAlbumService>().Quotas;
        await q.ConsumeFaceAsync(_studioA,false,default);Assert.Equal(1,(await q.UsageAsync(_studioA,default)).SoLuotTim);
    }

    [Fact]
    public async Task AssignmentCannotExceedPackageDuration()
    {
        _client.DefaultRequestHeaders.Add("X-TestAdmin","true");
        var start=DateTime.UtcNow.AddDays(100).Date;
        int id;using(var scope=_server.Services.CreateScope())id=(await scope.ServiceProvider.GetRequiredService<UngDungDbContext>().GoiDichVus.SingleAsync()).Id;
        var response=await SharedPostAsync("/Admin/DangKyGoi/GanGoi","",new(){["StudioId"]=_studioA.ToString(),["GoiDichVuId"]=id.ToString(),["NgayBatDau"]=start.ToString("yyyy-MM-ddTHH:mm"),["NgayHetHan"]=start.AddDays(31).ToString("yyyy-MM-ddTHH:mm")});
        Assert.Equal(HttpStatusCode.OK,response.StatusCode);Assert.Contains("vượt số ngày hiệu lực",WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        using var verify=_server.Services.CreateScope();Assert.Equal(1,await verify.ServiceProvider.GetRequiredService<UngDungDbContext>().DangKyGois.CountAsync());
    }

    [Fact]
    public async Task EditingFractionalGiBLimitDoesNotChangeItsExactBytes()
    {
        const long bytes=10737418;
        await ConfigurePlanAsync(p=>p.DungLuongToiDaBytes=bytes);
        _client.DefaultRequestHeaders.Add("X-TestAdmin","true");
        int id;using(var scope=_server.Services.CreateScope())id=(await scope.ServiceProvider.GetRequiredService<UngDungDbContext>().GoiDichVus.SingleAsync()).Id;
        var path="/Admin/GoiDichVu/ChinhSua/"+id;
        var page=await _client.GetStringAsync(path);Assert.Matches("name=\"DungLuongToiDaGiB\"[^>]*value=\"0.01\"",page);
        var result=await SharedPostAsync(path,"",new(){["TenGoi"]="Updated price",["GiaDichVu"]="125000",["SoNgayHieuLuc"]="30",["DungLuongToiDaGiB"]="0.01",["SoAlbumToiDaMoiThang"]="3",["SoAnhToiDaMoiAlbum"]="100",["SoNgayLuuToiDa"]="30",["DangHoatDong"]="true"});
        Assert.Equal(HttpStatusCode.Redirect,result.StatusCode);
        using var verify=_server.Services.CreateScope();Assert.Equal(bytes,(await verify.ServiceProvider.GetRequiredService<UngDungDbContext>().GoiDichVus.SingleAsync()).DungLuongToiDaBytes);
    }

    [Fact]
    public async Task InsufficientRescanAllowanceDoesNotInvalidateExistingIndex()
    {
        await ConfigurePlanAsync(p=>p.SoAnhQuetKhuonMatMoiThang=0);await PrepareSharedAsync();
        using var scope=_server.Services.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var photo=await db.HinhAnhs.SingleAsync(x=>x.Id==_photoA);photo.TrangThaiNhanDien=TrangThaiXuLy.HoanThanh;
        db.KhuonMatAnhs.Add(new(){HinhAnhId=_photoA,ConHieuLuc=true,VectorKhuonMat=new byte[512]});await db.SaveChangesAsync();
        await Assert.ThrowsAsync<PlanLimitException>(()=>scope.ServiceProvider.GetRequiredService<FaceIndexService>().QueueAsync(_studioA,_albumA,default));
        Assert.True((await db.KhuonMatAnhs.AsNoTracking().SingleAsync()).ConHieuLuc);
        Assert.Equal(TrangThaiXuLy.HoanThanh,(await db.HinhAnhs.AsNoTracking().SingleAsync(x=>x.Id==_photoA)).TrangThaiNhanDien);
        Assert.Empty(await db.CongViecNens.ToListAsync());
    }
}
