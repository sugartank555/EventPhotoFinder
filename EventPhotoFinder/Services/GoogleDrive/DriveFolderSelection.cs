using System.Text.Json;
using EventPhotoFinder.Models;
using EventPhotoFinder.Services.Photographer;

namespace EventPhotoFinder.Services.GoogleDrive;

public static class DriveFolderSelection
{
    public const int MaxFolders = 50;
    public static async Task<List<DriveFolder>> ResolveAsync(IGoogleDriveClient drive, string link, bool includeRoot, List<string> selectedIds, CancellationToken ct)
    {
        if (!ShareLinkService.TryParseDrive(link.Trim(), out var parent, out var key))
            throw new PhotographerException("Link thư mục mẹ không hợp lệ.");
        if (selectedIds.Count > MaxFolders || selectedIds.Any(id => string.IsNullOrWhiteSpace(id) || id.Length > 200))
            throw new PhotographerException($"Chọn tối đa {MaxFolders} thư mục con hợp lệ.");
        var wanted = selectedIds.ToHashSet(StringComparer.Ordinal);
        var selected = new List<DriveFolder>();
        if (includeRoot) selected.Add(new(parent, "Thư mục mẹ", key));
        if (!includeRoot && wanted.Count == 0) throw new PhotographerException("Chọn ít nhất một thư mục để lấy ảnh.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(30));
        string? token = null;
        var tokens = new HashSet<string>();
        for (var page = 0; wanted.Count > 0 && page < 100; page++)
        {
            var result = await drive.ListFoldersAsync(parent, key, token, timeout.Token);
            foreach (var folder in result.Folders)
                if (folder.Id != parent && wanted.Remove(folder.Id)) selected.Add(folder);
            token = result.NextPageToken;
            if (token == null) break;
            if (!tokens.Add(token)) throw new PhotographerException("Danh sách thư mục Google Drive bị lặp trang. Vui lòng kiểm tra lại.");
        }
        if (wanted.Count > 0) throw new PhotographerException("Một số thư mục đã chọn không còn nằm trực tiếp trong thư mục mẹ hoặc không truy cập được. Vui lòng kiểm tra lại link và chọn lại.");
        return selected;
    }

    public static List<DriveFolder> Sources(Album album) => album.ThuMucDriveDaChonJson == null
        ? [new(album.MaThuMucDrive, "Thư mục mẹ", album.KhoaTaiNguyenDrive)]
        : JsonSerializer.Deserialize<List<DriveFolder>>(album.ThuMucDriveDaChonJson)
            ?? throw new DriveException("DRIVE_FOLDER_SELECTION", "Không đọc được danh sách thư mục đã chọn.");
}
