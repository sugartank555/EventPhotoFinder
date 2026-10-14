using System.Security.Claims;
using Microsoft.AspNetCore.SignalR;

namespace EventPhotoFinder.Services.Chat;

// Revoked cookies must also stop receiving messages on an already open socket.
public sealed class ChatUserIdProvider : IUserIdProvider
{
    public string? GetUserId(HubConnectionContext connection)
    {
        var user = connection.User;
        var id = user.FindFirstValue(ClaimTypes.NameIdentifier);
        var role = user.FindFirstValue(ClaimTypes.Role);
        var version = user.FindFirstValue("AuthVersion");
        return id == null || role == null || version == null ? null : $"{id}:{role}:{version}";
    }
}
