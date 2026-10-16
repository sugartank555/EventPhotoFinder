using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;
namespace EventPhotoFinder.Services.GoogleDrive;
public sealed class GoogleDriveClient(HttpClient http, IOptions<GoogleDriveOptions> options) : IGoogleDriveClient
{
    private HttpRequestMessage Request(string path, string id, string? key)
    {
        if (string.IsNullOrWhiteSpace(options.Value.ApiKey)) throw new DriveException("DRIVE_NOT_CONFIGURED", "Chưa cấu hình Google Drive API key trên máy chủ. Vui lòng cấu hình GoogleDrive:ApiKey.");
        if (!Regex.IsMatch(id, "^[A-Za-z0-9_-]{1,200}$") || key != null && !Regex.IsMatch(key, "^[A-Za-z0-9_-]{1,500}$")) throw new DriveException("DRIVE_BAD_ID", "Mã thư mục hoặc resource key không hợp lệ.");
        var request = new HttpRequestMessage(HttpMethod.Get, "https://www.googleapis.com/drive/v3/" + path);
        request.Headers.Add("X-Goog-Api-Key", options.Value.ApiKey);
        if (!string.IsNullOrEmpty(key)) request.Headers.Add("X-Goog-Drive-Resource-Keys", $"{id}/{key}");
        return request;
    }
    private async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        HttpResponseMessage response;
        try { response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct); }
        catch (HttpRequestException) { throw new DriveException("DRIVE_NETWORK", "Không kết nối được Google Drive. Hệ thống sẽ thử lại.", true); }
        if (response.IsSuccessStatusCode) return response;
        var status = response.StatusCode;
        var body = await response.Content.ReadAsStringAsync(ct);
        response.Dispose();
        if (body.Contains("downloadQuotaExceeded", StringComparison.Ordinal))
            throw new DriveException("DRIVE_DOWNLOAD_QUOTA", "Google Drive đã giới hạn tải ảnh gốc của tệp này. Chờ giới hạn được gỡ rồi thử lại; đây không phải lỗi quyền chia sẻ.");
        if (body.Contains("dailyLimitExceeded", StringComparison.Ordinal))
            throw new DriveException("DRIVE_DAILY_QUOTA", "Dự án Google Drive API đã hết hạn mức trong ngày. Kiểm tra Quotas của dự án trên Google Cloud, sau đó đồng bộ lại khi hạn mức được khôi phục.");
        if ((int)status == 429 || (int)status >= 500 || body.Contains("rateLimitExceeded") || body.Contains("userRateLimitExceeded") || body.Contains("quotaExceeded", StringComparison.Ordinal)) throw new DriveException("DRIVE_QUOTA", "Google Drive đang giới hạn lượt tải. Hệ thống sẽ thử lại sau.", true);
        if(body.Contains("API_KEY_IP_ADDRESS_BLOCKED"))throw new DriveException("DRIVE_KEY_IP_BLOCKED","Google đang chặn IP máy chủ. Thêm IP public của VPS vào danh sách IP được phép dùng Google Drive API key.");
        if(body.Contains("API_KEY_HTTP_REFERRER_BLOCKED"))throw new DriveException("DRIVE_KEY_REFERRER_BLOCKED","API key đang giới hạn theo website, nhưng ảnh được tải từ máy chủ. Dùng API key cho máy chủ với giới hạn IP của VPS.");
        if(body.Contains("API_KEY_SERVICE_BLOCKED"))throw new DriveException("DRIVE_KEY_SERVICE_BLOCKED","API key chưa cho phép Google Drive API. Kiểm tra API restrictions của khóa trên Google Cloud.");
        if (body.Contains("API_KEY_INVALID") || body.Contains("keyInvalid") || body.Contains("accessNotConfigured") || body.Contains("SERVICE_DISABLED")) throw new DriveException("DRIVE_API_KEY", "API key không hợp lệ hoặc Google Drive API chưa được bật.");
        if (body.Contains("insufficientFilePermissions", StringComparison.Ordinal) || body.Contains("insufficientPermissions", StringComparison.Ordinal))
            throw new DriveException("DRIVE_FILE_PERMISSION", "Google Drive từ chối quyền truy cập ảnh gốc. Kiểm tra quyền chia sẻ và quyền tải của từng ảnh bằng tab ẩn danh, không chỉ quyền của thư mục.");
        if (status is HttpStatusCode.Forbidden or HttpStatusCode.Unauthorized or HttpStatusCode.NotFound) throw new DriveException("DRIVE_ACCESS", $"Google Drive từ chối ảnh gốc (HTTP {(int)status}). Kiểm tra quyền 'Bất kỳ ai có liên kết', quyền tải của từng ảnh và resource key. Thumbnail có thể vẫn hiển thị khi ảnh gốc bị từ chối.");
        throw new DriveException("DRIVE_REQUEST", "Google Drive không chấp nhận yêu cầu. Kiểm tra liên kết thư mục và cấu hình API.");
    }
    public async Task CheckFolderAsync(string id, string? resourceKey, CancellationToken ct)
    {
        using var measurement = PhotoPipelineMetrics.Measure("drive.folder");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(60)); ct = timeout.Token;
        using var request = Request($"files/{Uri.EscapeDataString(id)}?fields=id,mimeType,trashed", id, resourceKey);
        using var response = await SendAsync(request, ct);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if (Text(json.RootElement, "mimeType") != "application/vnd.google-apps.folder" || json.RootElement.TryGetProperty("trashed", out var trashed) && trashed.GetBoolean()) throw new DriveException("DRIVE_NOT_FOLDER", "Liên kết không phải thư mục Google Drive đang hoạt động.");
    }
    public async Task<DrivePage> ListAsync(string id, string? resourceKey, string? pageToken, CancellationToken ct)
    {
        using var measurement = PhotoPipelineMetrics.Measure("drive.list");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(60)); ct = timeout.Token;
        var query = Uri.EscapeDataString($"'{id}' in parents and trashed = false and (mimeType = 'image/jpeg' or mimeType = 'image/png')");
        var path = $"files?q={query}&pageSize={Math.Clamp(options.Value.ImportPageSize, 8, 100)}&fields=nextPageToken,incompleteSearch,files(id,name,mimeType,size,resourceKey,version,md5Checksum,modifiedTime,thumbnailLink,capabilities(canDownload))";
        if (pageToken != null) path += "&pageToken=" + Uri.EscapeDataString(pageToken);
        using var request = Request(path, id, resourceKey);
        using var response = await SendAsync(request, ct);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ct));
        if (json.RootElement.TryGetProperty("incompleteSearch", out var incomplete) && incomplete.GetBoolean()) throw new DriveException("DRIVE_INCOMPLETE", "Drive trả về danh sách chưa đầy đủ. Hệ thống sẽ thử lại.", true);
        var images = new List<DriveImage>();
        foreach (var file in json.RootElement.GetProperty("files").EnumerateArray())
        {
            var canDownload = !file.TryGetProperty("capabilities", out var cap) || !cap.TryGetProperty("canDownload", out var can) || can.GetBoolean();
            images.Add(new DriveImage(Text(file,"id")!, Text(file,"name") ?? "Ảnh", Text(file,"mimeType")!, long.TryParse(Text(file,"size"), out var size) ? size : 0, Text(file,"resourceKey"), Text(file,"version"), Text(file,"md5Checksum"), DateTime.TryParse(Text(file,"modifiedTime"), null, System.Globalization.DateTimeStyles.AdjustToUniversal, out var modified) ? modified : null, canDownload, Text(file,"thumbnailLink")));
        }
        return new DrivePage(images, Text(json.RootElement,"nextPageToken"));
    }
    public async Task<DriveFolderPage> ListFoldersAsync(string id, string? resourceKey, string? pageToken, CancellationToken ct)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(30));
        // Validate the parent ID before placing it inside the Drive query expression.
        using var request = Request("files", id, resourceKey);
        var query = Uri.EscapeDataString($"'{id}' in parents and trashed = false and mimeType = 'application/vnd.google-apps.folder'");
        var url = $"https://www.googleapis.com/drive/v3/files?q={query}&pageSize=100&orderBy=name&fields=nextPageToken,incompleteSearch,files(id,name,resourceKey)";
        if (pageToken != null) url += "&pageToken=" + Uri.EscapeDataString(pageToken);
        request.RequestUri = new Uri(url);
        using var response = await SendAsync(request, timeout.Token);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(timeout.Token));
        if (json.RootElement.TryGetProperty("incompleteSearch", out var incomplete) && incomplete.GetBoolean())
            throw new DriveException("DRIVE_INCOMPLETE", "Google Drive chưa trả đủ danh sách thư mục. Vui lòng thử lại.", true);
        var folders = json.RootElement.GetProperty("files").EnumerateArray()
            .Select(f => new DriveFolder(Text(f, "id")!, Text(f, "name") ?? "Thư mục", Text(f, "resourceKey"))).ToList();
        return new(folders, Text(json.RootElement, "nextPageToken"));
    }
    // Drive thumbnail URLs expire. Consume them on the server; never persist or expose them.
    public async Task<byte[]?> DownloadThumbnailAsync(DriveImage file, CancellationToken ct)
    {
        using var measurement = PhotoPipelineMetrics.Measure("drive.thumbnail");
        if (!file.CanDownload || !Uri.TryCreate(file.ThumbnailLink, UriKind.Absolute, out var url) ||
            url.Scheme != "https" || !url.IsDefaultPort || url.UserInfo.Length != 0 ||
            !(url.Host.EndsWith(".googleusercontent.com", StringComparison.OrdinalIgnoreCase) || url.Host.Equals("googleusercontent.com", StringComparison.OrdinalIgnoreCase))) return null;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            // No API key or resource-key headers are forwarded to the image host.
            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (!response.IsSuccessStatusCode || response.Content.Headers.ContentLength > 2 * 1024 * 1024 ||
                response.Content.Headers.ContentType?.MediaType is not ("image/jpeg" or "image/png")) return null;
            await using var stream = await response.Content.ReadAsStreamAsync(timeout.Token);
            using var memory = new MemoryStream(); var buffer = new byte[32768]; int count;
            while ((count = await stream.ReadAsync(buffer, timeout.Token)) > 0)
            {
                if (memory.Length + count > 2 * 1024 * 1024) return null;
                await memory.WriteAsync(buffer.AsMemory(0,count), timeout.Token);
            }
            PhotoPipelineMetrics.RecordBytes("drive.thumbnail", memory.Length);
            return memory.ToArray();
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return null; }
        catch (HttpRequestException) { return null; }
        catch (IOException) { return null; }
    }
    public async Task<byte[]> DownloadAsync(DriveImage file, CancellationToken ct)
    {
        using var measurement = PhotoPipelineMetrics.Measure("drive.original");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct); timeout.CancelAfter(TimeSpan.FromSeconds(180)); ct = timeout.Token;
        var limit = Math.Clamp(options.Value.MaxFileMegabytes, 1, 200) * 1024L * 1024;
        if (!file.CanDownload) throw new DriveException("DRIVE_DOWNLOAD_DISABLED", "Chủ sở hữu đã tắt quyền tải ảnh.");
        if (file.Size > limit) throw new DriveException("IMAGE_TOO_LARGE", $"Ảnh vượt giới hạn {limit / 1024 / 1024} MB.");
        using var request = Request($"files/{Uri.EscapeDataString(file.Id)}?alt=media", file.Id, file.ResourceKey);
        HttpResponseMessage download;
        try { download = await SendAsync(request, ct); }
        catch (DriveException ex) when (ex.Code == "DRIVE_ACCESS")
        {
            // A publicly shared blob can be downloadable in an anonymous browser
            // even when the API rejects alt=media. Never use this for explicit
            // download restrictions, permission reasons or quota errors.
            download = await DownloadPublicAsync(file, ct);
        }
        using var response = download;
        if (response.Content.Headers.ContentLength > limit) throw new DriveException("IMAGE_TOO_LARGE", "Ảnh vượt dung lượng cho phép.");
        var mime = response.Content.Headers.ContentType?.MediaType;
        if (mime is not ("image/jpeg" or "image/png" or "application/octet-stream")) throw new DriveException("IMAGE_TYPE", "Drive không trả về ảnh JPEG/PNG.");
        await using var stream = await response.Content.ReadAsStreamAsync(ct);
        using var memory = new MemoryStream(); var buffer = new byte[65536]; int read;
        while ((read = await stream.ReadAsync(buffer, ct)) > 0)
        { if (memory.Length + read > limit) throw new DriveException("IMAGE_TOO_LARGE", "Ảnh vượt dung lượng cho phép."); await memory.WriteAsync(buffer.AsMemory(0,read), ct); }
        PhotoPipelineMetrics.RecordBytes("drive.original", memory.Length);
        var bytes = memory.ToArray();
        // A file can change between listing metadata and downloading alt=media.
        if (file.Checksum != null && Regex.IsMatch(file.Checksum,"^[a-fA-F0-9]{32}$") &&
            !Convert.ToHexString(System.Security.Cryptography.MD5.HashData(bytes)).Equals(file.Checksum,StringComparison.OrdinalIgnoreCase))
            throw new DriveException("DRIVE_SOURCE_CHANGED", "Ảnh đã thay đổi trong lúc nhập. Hệ thống sẽ đọc lại nguồn và thử lại.", true);
        return bytes;
    }
    private async Task<HttpResponseMessage> DownloadPublicAsync(DriveImage file, CancellationToken ct)
    {
        var address = new Uri("https://drive.usercontent.google.com/download?id=" + Uri.EscapeDataString(file.Id) + "&export=download"
            + (file.ResourceKey == null ? "" : "&resourcekey=" + Uri.EscapeDataString(file.ResourceKey)));
        for (var redirects = 0; redirects <= 3; redirects++)
        {
            // Fresh requests carry neither the API key nor resource-key headers.
            using var request = new HttpRequestMessage(HttpMethod.Get, address);
            HttpResponseMessage response;
            try { response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct); }
            catch (HttpRequestException) { throw new DriveException("DRIVE_NETWORK", "Không kết nối được đường tải công khai của Google Drive. Hệ thống sẽ thử lại.", true); }
            if (response.IsSuccessStatusCode) return response;
            if (response.StatusCode is HttpStatusCode.MovedPermanently or HttpStatusCode.Redirect or HttpStatusCode.SeeOther or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect)
            {
                var location = response.Headers.Location;
                response.Dispose();
                if (location == null || redirects == 3) break;
                var next = new Uri(address, location);
                if (next.Scheme != "https" || !next.IsDefaultPort || next.UserInfo.Length != 0 ||
                    !(next.Host.Equals("drive.usercontent.google.com", StringComparison.OrdinalIgnoreCase) ||
                      next.Host.Equals("drive.google.com", StringComparison.OrdinalIgnoreCase))) break;
                address = next;
                continue;
            }
            var status = (int)response.StatusCode;
            response.Dispose();
            if (status == 429 || status >= 500) throw new DriveException("DRIVE_QUOTA", "Đường tải công khai của Google Drive đang giới hạn lượt tải. Hệ thống sẽ thử lại.", true);
            throw new DriveException("DRIVE_ACCESS", $"Cả API và đường tải công khai đều từ chối ảnh gốc (HTTP {status}). Kiểm tra quyền tải của ảnh bằng tab ẩn danh.");
        }
        throw new DriveException("DRIVE_ACCESS", "Google Drive không trả về đường tải công khai hợp lệ cho ảnh gốc.");
    }
    private static string? Text(JsonElement element, string name) => element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null ? value.ToString() : null;
}




