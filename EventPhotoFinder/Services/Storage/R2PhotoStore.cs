using Amazon.Runtime;
using Amazon.S3;
using Amazon.S3.Model;
using System.Net;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Caching.Memory;
namespace EventPhotoFinder.Services.Storage;
public sealed class R2Options
{
    public bool Enabled {get;set;}
    public string AccountId {get;set;}="";
    public string BucketName {get;set;}="";
    public string AccessKeyId {get;set;}="";
    public string SecretAccessKey {get;set;}="";
    public string KeyPrefix {get;set;}="eventphotofinder";
    public int SignedUrlSeconds {get;set;}=60;
}
public interface IRemotePhotoStore
{
    Task<IReadOnlyList<StoredObject>> ListAsync(string prefix,CancellationToken ct) => Task.FromException<IReadOnlyList<StoredObject>>(new NotSupportedException("Kho lưu trữ chưa hỗ trợ đối soát."));
    bool Enabled {get;}
    bool RequiresRemoteCleanup => Enabled;
    Task UploadAsync(string relative,string localPath,CancellationToken ct);
    Task<bool> DownloadAsync(string relative,string localPath,CancellationToken ct);
    Task<string?> GetUrlAsync(string relative,string? downloadName,CancellationToken ct);
    Task DeleteAsync(string relative,CancellationToken ct);
    Task DeleteAlbumAsync(int albumId,CancellationToken ct);
}
public sealed record StoredObject(string Path,long Bytes);
public sealed class R2PhotoStore:IRemotePhotoStore,IDisposable
{
    private readonly R2Options _options;private readonly IAmazonS3? _client;
    private readonly MemoryCache _knownObjects=new(new MemoryCacheOptions{SizeLimit=3000});
    private readonly SemaphoreSlim[] metadataGates=Enumerable.Range(0,64).Select(_=>new SemaphoreSlim(1)).ToArray();
    public bool Enabled=>_options.Enabled;
    public bool RequiresRemoteCleanup=>Enabled || !string.IsNullOrWhiteSpace(_options.AccountId);
    public R2PhotoStore(IOptions<R2Options> options) : this(options,null) { }
    public R2PhotoStore(IOptions<R2Options> options,IAmazonS3? client)
    {
        _options=options.Value;if(!Enabled)return;
        if(!Regex.IsMatch(_options.AccountId,"^[a-fA-F0-9]{32}$") || !Regex.IsMatch(_options.BucketName,"^[a-z0-9][a-z0-9.-]{1,61}[a-z0-9]$") || string.IsNullOrWhiteSpace(_options.AccessKeyId)||string.IsNullOrWhiteSpace(_options.SecretAccessKey))throw new InvalidOperationException("Cấu hình R2 chưa đủ AccountId, BucketName, AccessKeyId và SecretAccessKey.");
        _client=client ?? new AmazonS3Client(new BasicAWSCredentials(_options.AccessKeyId,_options.SecretAccessKey),new AmazonS3Config {
            ServiceURL=$"https://{_options.AccountId}.r2.cloudflarestorage.com",ForcePathStyle=true,AuthenticationRegion="auto",
            RequestChecksumCalculation=RequestChecksumCalculation.WHEN_REQUIRED,ResponseChecksumValidation=ResponseChecksumValidation.WHEN_REQUIRED,Timeout=TimeSpan.FromMinutes(5),MaxErrorRetry=2
        });
    }
    public string ObjectKey(string relative)
    {
        if(relative.Contains((char)92) || relative.StartsWith('/') || relative.Split('/').Any(x=>x==".." || x=="." || x.Length==0) || !(relative.StartsWith("albums/",StringComparison.Ordinal)||relative.StartsWith("logos/",StringComparison.Ordinal)))throw new InvalidOperationException("Đường dẫn object ảnh không hợp lệ.");
        var prefix=_options.KeyPrefix.Trim('/');if(!Regex.IsMatch(prefix,"^[A-Za-z0-9_-]+$"))throw new InvalidOperationException("R2 KeyPrefix không hợp lệ.");
        return prefix+"/"+relative;
    }
    public async Task UploadAsync(string relative,string localPath,CancellationToken ct)
    {
        if(!Enabled)return;
        var key=ObjectKey(relative);var info=new FileInfo(localPath);if(info.Length>200L*1024*1024)throw new InvalidOperationException("Ảnh vượt giới hạn 200 MB.");
        await using var input=File.OpenRead(localPath);var hash=Convert.ToHexString(await SHA256.HashDataAsync(input,ct));input.Position=0;
        var request=new PutObjectRequest{BucketName=_options.BucketName,Key=key,InputStream=input,AutoCloseStream=false,ContentType=Mime(relative),DisablePayloadSigning=true,DisableDefaultChecksumValidation=true};
        request.Metadata["sha256"]=hash;
        await _client!.PutObjectAsync(request,ct);
        var check=await _client.GetObjectMetadataAsync(new GetObjectMetadataRequest{BucketName=_options.BucketName,Key=key},ct);
        if(check.ContentLength!=info.Length || !string.Equals(check.Metadata["x-amz-meta-sha256"],hash,StringComparison.OrdinalIgnoreCase))throw new IOException("Không xác nhận được toàn vẹn file trên R2.");
        Remember(key);
    }
    public async Task<bool> DownloadAsync(string relative,string localPath,CancellationToken ct)
    {
        if(!Enabled)return false;var key=ObjectKey(relative);
        GetObjectResponse response;
        try {response=await _client!.GetObjectAsync(new GetObjectRequest{BucketName=_options.BucketName,Key=key},ct);}
        catch(AmazonS3Exception ex)when(ex.StatusCode==HttpStatusCode.NotFound){return false;}
        using(response)
        {
            if(response.ContentLength>200L*1024*1024)throw new IOException("Ảnh R2 vượt giới hạn 200 MB.");
            Directory.CreateDirectory(Path.GetDirectoryName(localPath)!);var temporary=localPath+"."+Guid.NewGuid().ToString("N")+".tmp";
            try
            {
                await using(var output=new FileStream(temporary,FileMode.CreateNew,FileAccess.Write,FileShare.None,65536,true))
                {
                    var buffer=new byte[65536];int count;long total=0;
                    while((count=await response.ResponseStream.ReadAsync(buffer,ct))>0){total+=count;if(total>200L*1024*1024)throw new IOException("Ảnh R2 vượt giới hạn 200 MB.");await output.WriteAsync(buffer.AsMemory(0,count),ct);}
                }
                var expected=response.Metadata["x-amz-meta-sha256"];
                if(!string.IsNullOrEmpty(expected)){await using var verify=File.OpenRead(temporary);var actual=Convert.ToHexString(await SHA256.HashDataAsync(verify,ct));if(!actual.Equals(expected,StringComparison.OrdinalIgnoreCase))throw new IOException("Ảnh R2 không khớp checksum.");}
                File.Move(temporary,localPath,true);return true;
            }
            finally{if(File.Exists(temporary))File.Delete(temporary);}
        }
    }
    public async Task<string?> GetUrlAsync(string relative,string? downloadName,CancellationToken ct)
    {
        if(!Enabled)return null;var key=ObjectKey(relative);
        if(!_knownObjects.TryGetValue(key,out bool exists)) {
            var gate=metadataGates[(uint)StringComparer.Ordinal.GetHashCode(key) % (uint)metadataGates.Length];
            await gate.WaitAsync(ct);
            try {
                if(!_knownObjects.TryGetValue(key,out exists)) {
                    try{await _client!.GetObjectMetadataAsync(new GetObjectMetadataRequest{BucketName=_options.BucketName,Key=key},ct);Remember(key);exists=true;}
                    catch(AmazonS3Exception ex)when(ex.StatusCode==HttpStatusCode.NotFound){_knownObjects.Set(key,false,new MemoryCacheEntryOptions{Size=1,AbsoluteExpirationRelativeToNow=TimeSpan.FromSeconds(3)});exists=false;}
                }
            }
            finally{gate.Release();}
        }
        if(!exists)return null;
        var request=new GetPreSignedUrlRequest{BucketName=_options.BucketName,Key=key,Verb=HttpVerb.GET,Expires=DateTime.UtcNow.AddSeconds(Math.Clamp(_options.SignedUrlSeconds,15,120))};
        request.ResponseHeaderOverrides.CacheControl=downloadName == null ? $"private, max-age={Math.Min(60,Math.Clamp(_options.SignedUrlSeconds,15,120))}, immutable" : "private, no-store";
        if(downloadName!=null)request.ResponseHeaderOverrides.ContentDisposition="attachment; filename*=UTF-8''"+Uri.EscapeDataString(Path.GetFileName(downloadName.Replace((char)92,(char)47)));
        return await _client!.GetPreSignedURLAsync(request);
    }
    private void Remember(string key)=>_knownObjects.Set(key,true,new MemoryCacheEntryOptions{Size=1,AbsoluteExpirationRelativeToNow=TimeSpan.FromSeconds(60)});
    public async Task DeleteAlbumAsync(int albumId,CancellationToken ct)
    {
        if(albumId<=0)throw new ArgumentOutOfRangeException(nameof(albumId));
        if(!Enabled)return;
        var marker=ObjectKey($"albums/{albumId}/cleanup-marker.jpg");
        var prefix=marker[..(marker.LastIndexOf('/')+1)];
        while(true) {
            ct.ThrowIfCancellationRequested();
            var page=await _client!.ListObjectsV2Async(new ListObjectsV2Request{BucketName=_options.BucketName,Prefix=prefix,MaxKeys=1000},ct);
            var objects=page.S3Objects ?? new List<S3Object>();
            if(objects.Count==0){if(page.IsTruncated==true)throw new IOException("Danh sách R2 chưa đầy đủ.");return;}
            if(objects.Any(x=>!x.Key.StartsWith(prefix,StringComparison.Ordinal)))throw new IOException("R2 trả về object ngoài phạm vi album.");
            var result=await _client.DeleteObjectsAsync(new DeleteObjectsRequest{BucketName=_options.BucketName,Quiet=true,Objects=objects.Select(x=>new KeyVersion{Key=x.Key}).ToList()},ct);
            foreach(var item in objects)_knownObjects.Remove(item.Key);
            if(result.DeleteErrors?.Count>0)throw new IOException("R2 chưa xóa được tất cả object của album. Hệ thống sẽ thử lại.");
            // Re-list the first page after deletion: includes orphan/cache objects, without skipping shifted pages.
        }
    }
    public async Task DeleteAsync(string relative,CancellationToken ct){if(Enabled){var key=ObjectKey(relative);_knownObjects.Remove(key);await _client!.DeleteObjectAsync(new DeleteObjectRequest{BucketName=_options.BucketName,Key=key},ct);}}
    public async Task<IReadOnlyList<StoredObject>> ListAsync(string relativePrefix,CancellationToken ct)
    {
        if(!Enabled)throw new InvalidOperationException("R2 đang tắt, không thể đối soát cloud.");
        var marker=ObjectKey(relativePrefix+"listing");var prefix=marker[..^7];
        var rootLength=prefix.Length-relativePrefix.Length;
        var result=new List<StoredObject>();string? token=null;var seen=new HashSet<string>();
        do{
            var page=await _client!.ListObjectsV2Async(new ListObjectsV2Request{BucketName=_options.BucketName,Prefix=prefix,ContinuationToken=token,MaxKeys=1000},ct);
            foreach(var item in page.S3Objects??[]){
                if(!item.Key.StartsWith(prefix,StringComparison.Ordinal))throw new IOException("Object nằm ngoài phạm vi đối soát.");
                if(item.Key.EndsWith('/'))continue;
                if(!item.Size.HasValue || item.Size<0)throw new IOException("R2 chưa cung cấp kích thước tệp để đối soát.");
                result.Add(new(item.Key[rootLength..],item.Size.Value));
            }
            token=page.IsTruncated==true?page.NextContinuationToken:null;
            if(page.IsTruncated==true && (string.IsNullOrEmpty(token) || !seen.Add(token)))throw new IOException("Phân trang đối soát R2 không hợp lệ.");
        }while(token!=null);
        return result;
    }
    public static string Mime(string path)=>Path.GetExtension(path).ToLowerInvariant() switch{".png"=>"image/png",".jpg" or ".jpeg"=>"image/jpeg",".webp"=>"image/webp",_=>throw new InvalidOperationException("Loại ảnh không hỗ trợ.")};
    public void Dispose(){_knownObjects.Dispose();_client?.Dispose();}
}


