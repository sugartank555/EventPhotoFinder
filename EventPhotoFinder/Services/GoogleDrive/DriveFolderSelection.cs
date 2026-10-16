using System.Text.Json;
using EventPhotoFinder.Models;
using EventPhotoFinder.Services.Photographer;

namespace EventPhotoFinder.Services.GoogleDrive;

public static class DriveFolderSelection
{
    public const int MaxFolders = 50;
    public static async Task<List<DriveFolder>> ResolveAsync(IGoogleDriveClient drive, string link, bool includeRoot, List<string> selectedIds, CancellationToken ct, IReadOnlyList<string>? selectedPaths = null)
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
        if (selectedPaths?.Count > MaxFolders) throw new PhotographerException("Danh sách đường dẫn thư mục không hợp lệ.");
        var paths = new Dictionary<string, string[]>(StringComparer.Ordinal);
        foreach (var text in selectedPaths ?? Array.Empty<string>())
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 26000) throw new PhotographerException("Đường dẫn thư mục không hợp lệ hoặc quá dài.");
            var parts = text.Split('/');
            if (parts.Length < 2 || parts.Length > 128 || parts[0] != parent ||
                parts.Any(id => !System.Text.RegularExpressions.Regex.IsMatch(id, "^[A-Za-z0-9_-]{1,200}$")) ||
                parts.Distinct(StringComparer.Ordinal).Count() != parts.Length || !paths.TryAdd(parts[^1], parts))
                throw new PhotographerException("Đường dẫn thư mục đã chọn không hợp lệ. Vui lòng chọn lại từ thư mục mẹ.");
        }
        var cache = new Dictionary<string, ChildFolderCache>(StringComparer.Ordinal);
        foreach (var id in wanted)
        {
            var path = paths.GetValueOrDefault(id) ?? [parent, id];
            var current = new DriveFolder(parent, "Thư mục mẹ", key);
            foreach (var childId in path.Skip(1))
            {
                if (!cache.TryGetValue(current.Id, out var children)) cache[current.Id] = children = new();
                while (!children.Folders.ContainsKey(childId) && !children.Complete)
                {
                    if (++children.Pages > 100) throw new PhotographerException("Thư mục có quá nhiều trang dữ liệu. Hãy chọn một thư mục mẹ nhỏ hơn.");
                    var result = await drive.ListFoldersAsync(current.Id, current.ResourceKey, children.NextPage, timeout.Token);
                    foreach (var folder in result.Folders) children.Folders.TryAdd(folder.Id, folder);
                    children.NextPage = result.NextPageToken;
                    children.Complete = children.NextPage == null;
                    if (!children.Complete && !children.Tokens.Add(children.NextPage!))
                        throw new PhotographerException("Danh sách thư mục Google Drive bị lặp trang. Vui lòng kiểm tra lại.");
                }
                if (!children.Folders.TryGetValue(childId, out var child))
                    throw new PhotographerException("Một số thư mục đã chọn không còn nằm trong nhánh thư mục mẹ hoặc không truy cập được. Vui lòng mở lại cây thư mục và chọn lại.");
                current = child;
            }
            selected.Add(current);
        }
        return selected;
    }

    private sealed class ChildFolderCache
    {
        public Dictionary<string, DriveFolder> Folders { get; } = new(StringComparer.Ordinal);
        public HashSet<string> Tokens { get; } = new();
        public string? NextPage;
        public bool Complete;
        public int Pages;
    }

    public static List<DriveFolder> Sources(Album album) => album.ThuMucDriveDaChonJson == null
        ? [new(album.MaThuMucDrive, "Thư mục mẹ", album.KhoaTaiNguyenDrive)]
        : JsonSerializer.Deserialize<List<DriveFolder>>(album.ThuMucDriveDaChonJson)
            ?? throw new DriveException("DRIVE_FOLDER_SELECTION", "Không đọc được danh sách thư mục đã chọn.");
}
