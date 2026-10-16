using EventPhotoFinder.Services.Photographer;

namespace EventPhotoFinder.Services.GoogleDrive;

public sealed record DriveFolderCheckResult(string Status, string Message);

public static class DriveFolderCheck
{
    public static async Task<DriveFolderCheckResult> CheckAsync(IGoogleDriveClient drive, string? link, CancellationToken ct)
    {
        if (link?.Length > 2000 || !ShareLinkService.TryParseDrive(link?.Trim(), out var folder, out var key))
            return new("invalid", "Link chưa hợp lệ. Hãy dán liên kết thư mục https://drive.google.com/drive/folders/...");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromSeconds(12));
        try
        {
            // The Drive client uses an API key, without the photographer's Google credentials.
            await drive.CheckFolderAsync(folder, key, timeout.Token);
            return new("public", "Thư mục công khai — hệ thống truy cập được.");
        }
        catch (DriveException ex) when (ex.Code is "DRIVE_ACCESS" or "DRIVE_FILE_PERMISSION")
        {
            return new("inaccessible", "Hệ thống chưa truy cập được thư mục. Link có thể đang riêng tư, đã bị xóa hoặc không tồn tại. Trong Google Drive, chọn Chia sẻ → Quyền truy cập chung → Bất kỳ ai có đường liên kết → Người xem, rồi kiểm tra lại.");
        }
        catch (DriveException ex) when (ex.Code is "DRIVE_NOT_FOLDER" or "DRIVE_BAD_ID")
        {
            return new("invalid", "Liên kết không phải thư mục Google Drive đang hoạt động.");
        }
        catch (DriveException ex)
        {
            return new("error", ex.Transient ? "Google Drive đang bận hoặc mất kết nối. Vui lòng kiểm tra lại sau." : "Máy chủ chưa kiểm tra được Google Drive. Vui lòng liên hệ quản trị viên kiểm tra cấu hình Google Drive API.");
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            return new("error", "Google Drive phản hồi quá lâu. Vui lòng kiểm tra lại.");
        }
    }
}
