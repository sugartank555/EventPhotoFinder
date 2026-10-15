using EventPhotoFinder.Services.Storage;
using EventPhotoFinder.Options;
using Microsoft.Extensions.Options;
using SkiaSharp;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Services.Photographer;
public sealed class PrivatePhotoStorage
{
    private static readonly SemaphoreSlim LogoSlots = new(2);
    private static readonly SemaphoreSlim[] Downloads = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1)).ToArray();
    private readonly string _root;
    private readonly IRemotePhotoStore? _remote;
    private readonly IServiceScopeFactory? _scopes;
    public bool RemoteEnabled => _remote?.Enabled == true;
    public string RootPath => _root;
    private readonly ILogger<PrivatePhotoStorage> _logger;
    public PrivatePhotoStorage(IWebHostEnvironment environment, IOptions<PhotographerOptions> options, ILogger<PrivatePhotoStorage> logger, IRemotePhotoStore? remote = null,IServiceScopeFactory? scopes = null)
    {
        _root = Path.GetFullPath(options.Value.DataRoot, environment.ContentRootPath);
        var publicRoot = Path.GetFullPath(string.IsNullOrWhiteSpace(environment.WebRootPath) ? Path.Combine(environment.ContentRootPath, "wwwroot") : environment.WebRootPath);
        if (_root.Equals(publicRoot, StringComparison.OrdinalIgnoreCase) || _root.StartsWith(publicRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("Photographer:DataRoot phải nằm ngoài wwwroot.");
        _logger = logger; _remote = remote; _scopes=scopes;
    }
    public string? Resolve(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(relativePath) || Path.IsPathRooted(relativePath)) return null;
        var full = Path.GetFullPath(Path.Combine(_root, relativePath));
        if (!full.StartsWith(_root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) return null;
        for (var current = new FileInfo(full) as FileSystemInfo; current != null; current = current is FileInfo file ? file.Directory : ((DirectoryInfo)current).Parent)
        {
            if (current.Exists && (current.Attributes & FileAttributes.ReparsePoint) != 0) return null;
            if (current.FullName.Equals(_root, StringComparison.OrdinalIgnoreCase)) break;
        }
        return full;
    }
    public async Task<IReadOnlyList<StoredObject>> ListAsync(string prefix,CancellationToken ct)
    {
        if(RemoteEnabled)return await _remote!.ListAsync(prefix,ct);
        if(_remote?.RequiresRemoteCleanup==true)throw new PhotographerException("R2 đang tắt; bật lại trước khi đối soát dung lượng.");
        var folder=Resolve(prefix.TrimEnd('/')) ?? throw new IOException("Đường dẫn đối soát không hợp lệ.");
        if(!Directory.Exists(folder))return [];
        return Directory.EnumerateFiles(folder,"*",new EnumerationOptions{RecurseSubdirectories=true,AttributesToSkip=FileAttributes.ReparsePoint})
            .Where(p=>!p.EndsWith(".tmp",StringComparison.OrdinalIgnoreCase))
            .Select(p=>new StoredObject(Path.GetRelativePath(_root,p).Replace('\\','/'),new FileInfo(p).Length)).ToList();
    }
    public async Task WriteAsync(string relative,byte[] bytes,CancellationToken ct)
    {
        await RequireWritableAlbumAsync(relative,ct);
        using var quotaScope=_scopes?.CreateScope();
        var quota=quotaScope?.ServiceProvider.GetRequiredService<StorageQuotaService>();
        var lease=quota==null?null:await quota.ReserveAsync(relative,bytes.LongLength,ct);
        using var measurement = EventPhotoFinder.Services.GoogleDrive.PhotoPipelineMetrics.Measure("storage.write");
        var path=Resolve(relative) ?? throw new IOException("Đường dẫn ảnh không hợp lệ.");
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp=path+"."+Guid.NewGuid().ToString("N")+".tmp";
        try {
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromMinutes(4));
            await File.WriteAllBytesAsync(temp,bytes,deadline.Token);
            if(RemoteEnabled)await _remote!.UploadAsync(relative,temp,deadline.Token);
            try {await RequireWritableAlbumAsync(relative,deadline.Token);}
            catch {if(RemoteEnabled)await _remote!.DeleteAsync(relative,ct);throw;}
            File.Move(temp,path,true);
            if(quota!=null)await quota.CompleteAsync(lease,deadline.Token);
        }
        finally {if(File.Exists(temp))File.Delete(temp);}
    }
    public async Task<string?> GetLocalPathAsync(string? relative,CancellationToken ct)
    {
        var path=Resolve(relative);if(path==null)return null;
        if(File.Exists(path))return path;
        if (!RemoteEnabled) return null;
        var gate = Downloads[(uint)StringComparer.Ordinal.GetHashCode(path) % (uint)Downloads.Length];
        if (!await gate.WaitAsync(TimeSpan.FromSeconds(30), ct)) throw new IOException("Ảnh đang được tải. Vui lòng thử lại.");
        try {
            if (File.Exists(path)) return path;
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromMinutes(4));
            await RequireWritableAlbumAsync(relative!,deadline.Token);
            if(!await _remote!.DownloadAsync(relative!,path,deadline.Token))return null;
            try {await RequireWritableAlbumAsync(relative!,deadline.Token);}
            catch {File.Delete(path);throw;}
            return path;
        }
        finally { gate.Release(); }
    }
    public async Task<string?> GetRemoteUrlAsync(string? relative,string? downloadName,CancellationToken ct)
    {
        var path=Resolve(relative);if(path==null || !RemoteEnabled)return null;
        var url=await _remote!.GetUrlAsync(relative!,downloadName,ct);
        if(url==null && File.Exists(path)){
            using var deadline=CancellationTokenSource.CreateLinkedTokenSource(ct);deadline.CancelAfter(TimeSpan.FromMinutes(4));
            using var quotaScope=_scopes?.CreateScope();var quota=quotaScope?.ServiceProvider.GetRequiredService<StorageQuotaService>();
            StorageLease? lease;
            try {lease=quota==null?null:await quota.ReserveAsync(relative!,new FileInfo(path).Length,deadline.Token);}
            catch(PlanLimitException){return null;} // Existing local copies remain readable without creating another cloud object.
            await _remote.UploadAsync(relative!,path,deadline.Token);
            if(quota!=null)await quota.CompleteAsync(lease,deadline.Token);
            url=await _remote.GetUrlAsync(relative!,downloadName,ct);
        }
        return url;
    }
    private async Task RequireWritableAlbumAsync(string relative,CancellationToken ct)
    {
        if(_scopes==null || !relative.StartsWith("albums/",StringComparison.Ordinal))return;
        var parts=relative.Split('/');if(parts.Length<3 || !int.TryParse(parts[1],out var albumId) || albumId<=0)throw new IOException("Đường dẫn album không hợp lệ.");
        using var scope=_scopes.CreateScope();var db=scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        if(!await db.Albums.AsNoTracking().AnyAsync(a=>a.Id==albumId && a.TrangThai!=TrangThaiAlbum.DangXoa && a.TrangThai!=TrangThaiAlbum.HetHan && a.NgayHetHan>DateTime.UtcNow,ct))
            throw new IOException("Album đã bị xóa hoặc hết hạn, không thể ghi thêm ảnh.");
    }
    public async Task DeleteAlbumAsync(int albumId,CancellationToken ct)
    {
        if(albumId<=0)throw new ArgumentOutOfRangeException(nameof(albumId));
        if(_remote?.RequiresRemoteCleanup==true && !RemoteEnabled)throw new IOException("R2 đang tắt. Bật lại R2 để dọn dữ liệu album trên cloud.");
        // Prefix deletion covers original, thumbnail, preview, display and unreferenced partial uploads.
        if(RemoteEnabled)await _remote!.DeleteAlbumAsync(albumId,ct);
        var directory=Resolve($"albums/{albumId}") ?? throw new IOException("Thư mục album không hợp lệ.");
        if(Directory.Exists(directory)) {
            var pending=new Stack<string>();pending.Push(directory);
            while(pending.TryPop(out var current))foreach(var entry in Directory.EnumerateFileSystemEntries(current)) {
                ct.ThrowIfCancellationRequested();var attributes=File.GetAttributes(entry);
                if((attributes&FileAttributes.ReparsePoint)!=0)throw new IOException("Không dọn thư mục album có liên kết filesystem.");
                if((attributes&FileAttributes.Directory)!=0)pending.Push(entry);
            }
            Directory.Delete(directory,true);
        }
        using var quotaScope=_scopes?.CreateScope();
        if(quotaScope!=null)await quotaScope.ServiceProvider.GetRequiredService<StorageQuotaService>().RemoveAsync(null,albumId,ct);
    }
    public async Task DeleteAsync(string? relative,CancellationToken ct=default)
    {
        var path=Resolve(relative);if(path==null)return;
        if(RemoteEnabled)await _remote!.DeleteAsync(relative!,ct);
        File.Delete(path);
        using var quotaScope=_scopes?.CreateScope();
        if(quotaScope!=null)await quotaScope.ServiceProvider.GetRequiredService<StorageQuotaService>().RemoveAsync(relative,null,ct);
    }
    // Remove only the disposable local copy; the authoritative object remains in R2.
    public void EvictLocalPath(string path)
    {
        if(!RemoteEnabled)return;
        var full=Path.GetFullPath(path);
        if(!full.StartsWith(_root+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase))return;
        var relative=Path.GetRelativePath(_root,full).Replace((char)92,(char)47);
        if(!(relative.StartsWith("albums/",StringComparison.Ordinal)||relative.StartsWith("logos/",StringComparison.Ordinal)) || Resolve(relative)==null)return;
        try { File.Delete(full); } catch (IOException) { _logger.LogDebug("Bản cache đang được sử dụng, giữ lại để dọn sau."); }
    }
    public async Task<string> SaveLogoAsync(int studioId, IFormFile upload, CancellationToken ct)
    {
        if (upload.Length is <= 0 or > 2 * 1024 * 1024) throw new PhotographerException("Logo phải có dung lượng từ 1 byte đến 2 MB.");
        await LogoSlots.WaitAsync(ct);
        try
        {
            await using var input = upload.OpenReadStream();
            using var buffer = new MemoryStream();
            var chunk = new byte[16384];
            int read;
            while ((read = await input.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + read > 2 * 1024 * 1024) throw new PhotographerException("Logo vượt quá 2 MB.");
                await buffer.WriteAsync(chunk.AsMemory(0, read), ct);
            }
            using var data = SKData.CreateCopy(buffer.ToArray());
            using var codec = SKCodec.Create(data);
            if (codec == null || codec.EncodedFormat is not (SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Png)) throw new PhotographerException("Logo phải là ảnh JPEG hoặc PNG hợp lệ.");
            var info = codec.Info;
            if (info.Width < 32 || info.Height < 32 || info.Width > 4096 || info.Height > 4096 || (long)info.Width * info.Height > 4_000_000)
                throw new PhotographerException("Logo cần tối thiểu 32 × 32 pixel, tối đa 4 triệu pixel và không quá 4096 pixel mỗi chiều.");
            using var decoded = new SKBitmap(new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul));
            if (codec.GetPixels(decoded.Info, decoded.GetPixels()) != SKCodecResult.Success) throw new PhotographerException("Không đọc được ảnh logo. Hãy thử một ảnh khác.");
            var scale = Math.Min(1d, 512d / Math.Max(info.Width, info.Height));
            using var output = new SKBitmap(Math.Max(1, (int)(info.Width * scale)), Math.Max(1, (int)(info.Height * scale)));
            using (var canvas = new SKCanvas(output))
            {
                canvas.Clear(SKColors.Transparent);
                canvas.DrawBitmap(decoded, new SKRect(0, 0, output.Width, output.Height));
            }
            using var png = output.Encode(SKEncodedImageFormat.Png, 100);
            var relative = $"logos/{studioId}/{Guid.NewGuid():N}.png";
            var path = Resolve(relative) ?? throw new PhotographerException("Không thể lưu logo vào thư mục dữ liệu.");
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            try { await WriteAsync(relative, png.ToArray(), ct); }
            catch { await DeleteLogoAsync(relative, studioId); throw; }
            return relative;
        }
        finally { LogoSlots.Release(); }
    }
    public async Task DeleteLogoAsync(string? relativePath, int studioId)
    {
        if (relativePath == null || !relativePath.StartsWith($"logos/{studioId}/", StringComparison.Ordinal)) return;
        var path = Resolve(relativePath);
        if (path == null) return;
        try { await DeleteAsync(relativePath); }
        catch (IOException ex) { _logger.LogWarning(ex, "Không thể dọn logo cũ của studio {StudioId}", studioId); }
        catch (UnauthorizedAccessException ex) { _logger.LogWarning(ex, "Không có quyền dọn logo cũ của studio {StudioId}", studioId); }
    }
}
public class PhotographerException(string message) : Exception(message);




