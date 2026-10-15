using System.Security.Cryptography;

namespace EventPhotoFinder.Services.FaceRecognition;

// Request-scoped query data; never reuse this for the persistent album index.
public sealed class SelfieAnalysis : IDisposable
{
    public const long MaxBytes = 200L * 1024 * 1024;
    private static readonly SemaphoreSlim slots = new(2);
    private bool disposed;
    public IReadOnlyList<DetectedFace> Faces { get; }
    private SelfieAnalysis(IReadOnlyList<DetectedFace> faces) => Faces = faces;

    public static async Task<SelfieAnalysis> CreateAsync(IFormFile? file, IFaceEngine engine, CancellationToken ct,Func<Task>? beginSearch=null)
    {
        if (!await slots.WaitAsync(0, ct)) throw new FaceException("Máy chủ đang xử lý các lượt tìm khác. Vui lòng thử lại sau.");
        try { return await AnalyzeAsync(file, engine, ct,beginSearch); }
        catch { slots.Release(); throw; }
    }

    private static async Task<SelfieAnalysis> AnalyzeAsync(IFormFile? file, IFaceEngine engine, CancellationToken ct,Func<Task>? beginSearch)
    {
        if (file == null || file.Length <= 0 || file.Length > MaxBytes)
            throw new FaceException("Chọn ảnh JPEG/PNG, tối đa 200 MB.");
        await using var input = file.OpenReadStream();
        using var buffer = new MemoryStream((int)file.Length);
        var chunk = new byte[65536];
        byte[]? bytes = null;
        try
        {
            int n;
            while ((n = await input.ReadAsync(chunk, ct)) > 0)
            {
                if (buffer.Length + n > MaxBytes) throw new FaceException("Ảnh vượt giới hạn 200 MB.");
                if (buffer.Length + n > file.Length) throw new FaceException("Dung lượng ảnh không hợp lệ. Vui lòng chọn lại ảnh.");
                await buffer.WriteAsync(chunk.AsMemory(0, n), ct);
            }
            bytes = buffer.ToArray();
            if(beginSearch!=null)await beginSearch();
            return new SelfieAnalysis(await engine.AnalyzeBytesAsync(bytes, ct));
        }
        finally
        {
            CryptographicOperations.ZeroMemory(chunk);
            if (bytes != null) CryptographicOperations.ZeroMemory(bytes);
            if (buffer.TryGetBuffer(out var segment)) CryptographicOperations.ZeroMemory(segment.AsSpan());
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        foreach (var face in Faces) Array.Clear(face.Vector);
        slots.Release();
    }
}
