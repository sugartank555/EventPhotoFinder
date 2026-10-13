using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace EventPhotoFinder.Services.GoogleDrive;

public static class PhotoPipelineMetrics
{
    private static readonly Meter Meter = new("EventPhotoFinder.Photos", "1.0");
    private static readonly Histogram<double> Duration = Meter.CreateHistogram<double>("photo.stage.duration", "ms");
    private static readonly Counter<long> Bytes = Meter.CreateCounter<long>("photo.stage.bytes", "By");
    public static IDisposable Measure(string stage) => new Timing(stage);
    public static void RecordBytes(string stage, long bytes) => Bytes.Add(bytes, new KeyValuePair<string, object?>("stage", stage));
    private sealed class Timing(string stage) : IDisposable
    {
        private readonly long started = Stopwatch.GetTimestamp();
        public void Dispose() => Duration.Record(Stopwatch.GetElapsedTime(started).TotalMilliseconds, new KeyValuePair<string, object?>("stage", stage));
    }
}
