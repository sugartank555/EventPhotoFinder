using System.IO.Compression;
using System.Text;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.GoogleDrive;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
namespace EventPhotoFinder.Services.Downloads;
public sealed class SelectedPhotoZipResult(IReadOnlyList<HinhAnh> photos,int albumId,int studioId,UngDungDbContext db,DriveOriginalService originals,Func<Task<bool>>? accessCheck=null):IActionResult
{
    public async Task ExecuteResultAsync(ActionContext context)
    {
        var response=context.HttpContext.Response;var ct=context.HttpContext.RequestAborted;
        response.ContentType="application/zip";response.Headers.ContentDisposition=$"attachment; filename=album-{albumId}-anh-da-loc.zip";response.Headers.CacheControl="no-store";
        var control=context.HttpContext.Features.Get<IHttpBodyControlFeature>();var previous=control?.AllowSynchronousIO;
        if(control!=null)control.AllowSynchronousIO=true; // ZipArchive writes small headers/central directory synchronously.
        var errors=new List<string>();long total=0;
        try
        {
            using var zip=new ZipArchive(response.Body,ZipArchiveMode.Create,leaveOpen:true);
            foreach(var photo in photos)
            {
                ct.ThrowIfCancellationRequested();string? path=null;
                try
                {
                    if(!await ActiveAsync())throw new IOException("Album không còn hiệu lực.");
                    path=await originals.GetPathAsync(photo,ct);
                    if(!await ActiveAsync())throw new IOException("Album không còn hiệu lực.");
                    var size=new FileInfo(path).Length;
                    if(total+size>500L*1024*1024){errors.Add($"Ảnh #{photo.Id}: vượt tổng dung lượng 500 MB. Tải riêng ảnh này.");continue;}
                    await using var input=File.OpenRead(path);
                    var name=Path.GetFileName(photo.TenTepGoc.Replace((char)92,(char)47));
                    name=new string(name.Where(c=>!char.IsControl(c) && c!=':').ToArray());if(string.IsNullOrWhiteSpace(name))name="anh"+Path.GetExtension(path);
                    var entry=zip.CreateEntry($"{photo.Id}-{name}",CompressionLevel.NoCompression);
                    await using var output=entry.Open();await input.CopyToAsync(output,65536,ct);total+=size;
                }
                catch(OperationCanceledException)when(ct.IsCancellationRequested){throw;}
                catch(IOException){errors.Add($"Ảnh #{photo.Id}: không đọc được bản gốc. Hãy thử tải riêng.");}
                catch(Exception){errors.Add($"Ảnh #{photo.Id}: nguồn lưu trữ không trả về ảnh. Hãy thử tải riêng.");}
                finally{if(path!=null)originals.ReleaseLocalPath(path);}
            }
            if(errors.Count>0)
            {
                var entry=zip.CreateEntry("THONG-BAO.txt");await using var stream=entry.Open();var bytes=Encoding.UTF8.GetBytes(string.Join(Environment.NewLine,errors));await stream.WriteAsync(bytes,ct);
            }
        }
        finally{if(control!=null && previous.HasValue)control.AllowSynchronousIO=previous.Value;}
        async Task<bool> ActiveAsync()=>await db.Albums.AsNoTracking().AnyAsync(x=>x.Id==albumId && x.StudioId==studioId && x.NgayHetHan>DateTime.UtcNow && x.TrangThai!=TrangThaiAlbum.DangXoa && x.TrangThai!=TrangThaiAlbum.HetHan,ct) && (accessCheck==null || await accessCheck());
    }
}
