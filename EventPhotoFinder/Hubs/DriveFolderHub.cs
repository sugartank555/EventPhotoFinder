using System.Security.Claims;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models.Enums;
using EventPhotoFinder.Services.GoogleDrive;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.Hubs;

[Authorize(Policy = "ChiThoAnh")]
public sealed class DriveFolderHub(UngDungDbContext db, IGoogleDriveClient drive) : Hub
{
    public override async Task OnConnectedAsync()
    {
        await RequirePhotographerAsync();
        await base.OnConnectedAsync();
    }

    public async Task<DriveFolderCheckResult> CheckFolder(string? link)
    {
        await RequirePhotographerAsync();
        var now = DateTime.UtcNow;
        if (Context.Items.TryGetValue("LastDriveCheck", out var last) && last is DateTime time && now - time < TimeSpan.FromMilliseconds(500))
            return new("error", "Bạn kiểm tra quá nhanh. Vui lòng đợi một chút rồi thử lại.");
        Context.Items["LastDriveCheck"] = now;
        return await DriveFolderCheck.CheckAsync(drive, link, Context.ConnectionAborted);
    }

    private async Task RequirePhotographerAsync()
    {
        var id = int.TryParse(Context.User?.FindFirstValue(ClaimTypes.NameIdentifier), out var value) ? value : -1;
        var user = await db.NguoiDungs.AsNoTracking().SingleOrDefaultAsync(x => x.Id == id, Context.ConnectionAborted);
        if (user == null || !user.DangHoatDong || user.VaiTro != VaiTroNguoiDung.ThoAnh ||
            Context.User?.FindFirstValue("AuthVersion") != user.PhienBanXacThuc.ToString() ||
            !await db.Studios.AnyAsync(x => x.NguoiDungId == id, Context.ConnectionAborted))
            throw new HubException("Phiên đăng nhập đã hết hiệu lực. Vui lòng đăng nhập lại.");
    }

    public async Task<DriveFolderPage> BrowseFolders(string? link, string? pageToken)
    {
        await RequirePhotographerAsync();
        if (link?.Length > 2000 || pageToken?.Length > 2048 ||
            !EventPhotoFinder.Services.Photographer.ShareLinkService.TryParseDrive(link?.Trim(), out var id, out var key))
            throw new HubException("Link thư mục hoặc trang dữ liệu không hợp lệ.");
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(Context.ConnectionAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(15));
        try { return await drive.ListFoldersAsync(id, key, pageToken, timeout.Token); }
        catch (DriveException) { throw new HubException("Chưa đọc được thư mục con. Kiểm tra quyền chia sẻ hoặc thử lại sau."); }
        catch (OperationCanceledException) when (!Context.ConnectionAborted.IsCancellationRequested)
        { throw new HubException("Google Drive phản hồi quá lâu. Vui lòng thử lại."); }
    }
}
