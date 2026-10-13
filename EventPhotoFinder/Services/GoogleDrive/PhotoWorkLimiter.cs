using Microsoft.Extensions.Options;

namespace EventPhotoFinder.Services.GoogleDrive;

// Bounded admission and fixed lock stripes avoid an unbounded dictionary of photo IDs.
public sealed class PhotoWorkLimiter(IOptions<GoogleDriveOptions> options)
{
    public static PhotoWorkLimiter Default { get; } = new(Microsoft.Extensions.Options.Options.Create(new GoogleDriveOptions()));
    private readonly SemaphoreSlim slots = new(Math.Clamp(options.Value.ImageConcurrency, 1, 2));
    private readonly SemaphoreSlim admission = new(Math.Clamp(options.Value.ImageQueueCapacity, 2, 64));
    private readonly SemaphoreSlim[] keys = Enumerable.Range(0, 64).Select(_ => new SemaphoreSlim(1)).ToArray();

    public async Task<IDisposable> EnterAsync(string key, CancellationToken ct)
    {
        if (!admission.Wait(0)) throw new DriveException("IMAGE_BUSY", "Máy chủ đang xử lý ảnh. Vui lòng thử lại.", true);
        var stripe = keys[(uint)StringComparer.Ordinal.GetHashCode(key) % (uint)keys.Length];
        var locked = false;
        try
        {
            if (!await stripe.WaitAsync(TimeSpan.FromSeconds(30), ct)) throw new DriveException("IMAGE_BUSY", "Ảnh đang được xử lý. Vui lòng thử lại.", true);
            locked = true;
            if (!await slots.WaitAsync(TimeSpan.FromSeconds(30), ct)) throw new DriveException("IMAGE_BUSY", "Máy chủ đang xử lý ảnh. Vui lòng thử lại.", true);
            return new Lease(() => { slots.Release(); stripe.Release(); admission.Release(); });
        }
        catch { if (locked) stripe.Release(); admission.Release(); throw; }
    }

    private sealed class Lease(Action release) : IDisposable
    {
        private Action? action = release;
        public void Dispose() => Interlocked.Exchange(ref action, null)?.Invoke();
    }
}
