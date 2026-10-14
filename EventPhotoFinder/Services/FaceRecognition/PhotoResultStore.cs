using System.Security.Cryptography;
using Microsoft.Extensions.Caching.Memory;

namespace EventPhotoFinder.Services.FaceRecognition;

// Private, short-lived result snapshots. No selfie, embedding, image bytes or signed URL is retained.
public sealed class PhotoResultStore : IDisposable
{
    private readonly MemoryCache cache = new(new MemoryCacheOptions { SizeLimit = 64 * 1024 * 1024 });
    public string Save<T>(T result, DateTime expires, int photoCount) where T : class
    {
        var id = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
        cache.Set(id, result, new MemoryCacheEntryOptions {
            Size = 4096L + photoCount * 64L,
            SlidingExpiration = TimeSpan.FromMinutes(30),
            AbsoluteExpiration = new DateTimeOffset(DateTime.SpecifyKind(expires, DateTimeKind.Utc))
        });
        if (Read<T>(id) == null) throw new FaceException("Máy chủ chưa đủ bộ nhớ lưu kết quả. Vui lòng thử lọc lại sau.");
        return id;
    }
    public T? Read<T>(string? id) where T : class => id != null && id.Length == 64 && id.All(Uri.IsHexDigit) && cache.TryGetValue(id, out object? value) && value is T result ? result : null;
    public void Remove(string? id)
    {
        if (id != null && id.Length == 64 && id.All(Uri.IsHexDigit)) cache.Remove(id);
    }
    public void Dispose() => cache.Dispose();
}

public sealed record PhotoMatch(int PhotoId, float Score);
public sealed record PhotographerFaceResult(int AlbumId, int StudioId, DateTime SourceUpdated, float Threshold,
    int Compared, float? Nearest, PhotoMatch[] Matches);
