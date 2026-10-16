namespace EventPhotoFinder.Services.GoogleDrive;
public sealed class GoogleDriveOptions
{
    public string ApiKey { get; set; } = "";
    public int MaxFileMegabytes { get; set; } = 200;
    public int MaxPixels { get; set; } = 40_000_000;
    public int ImageConcurrency { get; set; } = 1;
    public int ImageQueueCapacity { get; set; } = 16;
    public int ImportPageSize { get; set; } = 100;
}
public sealed record DriveImage(string Id, string Name, string MimeType, long Size, string? ResourceKey, string? Version, string? Checksum, DateTime? ModifiedTime, bool CanDownload, string? ThumbnailLink = null);
public sealed record DrivePage(IReadOnlyList<DriveImage> Images, string? NextPageToken);
public sealed record DriveFolder(string Id, string Name, string? ResourceKey);
public sealed record DriveFolderPage(IReadOnlyList<DriveFolder> Folders, string? NextPageToken);
public sealed class DriveException(string code, string message, bool transient = false) : Exception(message)
{
    public string Code { get; } = code;
    public bool Transient { get; } = transient;
}
public interface IGoogleDriveClient
{
    Task CheckFolderAsync(string id, string? resourceKey, CancellationToken ct);
    Task<DriveFolderPage> ListFoldersAsync(string id, string? resourceKey, string? pageToken, CancellationToken ct)
        => Task.FromResult(new DriveFolderPage(Array.Empty<DriveFolder>(), null));
    Task<DrivePage> ListAsync(string id, string? resourceKey, string? pageToken, CancellationToken ct);
    Task<byte[]?> DownloadThumbnailAsync(DriveImage file, CancellationToken ct) => Task.FromResult<byte[]?>(null);
    Task<byte[]> DownloadAsync(DriveImage file, CancellationToken ct);
}



