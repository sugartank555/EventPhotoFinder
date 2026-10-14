using EventPhotoFinder.Services.Chat;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace EventPhotoFinder.Hubs;

[Authorize(Roles = "ThoAnh,QuanTriVien")]
public sealed class ChatHub(ChatService chat, ChatPresence presence) : Hub
{
    public override async Task OnConnectedAsync()
    {
        var user = await chat.AuthenticateAsync(Context.User!, Context.ConnectionAborted);
        if (user.VaiTro == EventPhotoFinder.Models.Enums.VaiTroNguoiDung.QuanTriVien)
            presence.Connect(Context.ConnectionId, Context.UserIdentifier!);
        await base.OnConnectedAsync();
    }

    public override Task OnDisconnectedAsync(Exception? exception)
    {
        presence.Disconnect(Context.ConnectionId);
        return base.OnDisconnectedAsync(exception);
    }

    public Task<List<ChatConversation>> Conversations(string? search) =>
        chat.ConversationsAsync(Context.User!, search, Context.ConnectionAborted);

    public Task<List<ChatMessage>> History(int photographerId, long? beforeId) =>
        chat.HistoryAsync(Context.User!, photographerId, beforeId, Context.ConnectionAborted);

    public async Task<ChatMessage> Send(int photographerId, string content, Guid requestId)
    {
        var message = await chat.SendAsync(Context.User!, photographerId, content, requestId, Context.ConnectionAborted);
        // The message is durable before delivery; reconnecting clients reload history.
        var recipients = await chat.RecipientsAsync(photographerId, Context.ConnectionAborted);
        await Clients.Users(recipients).SendAsync("MessageReceived", message);
        return message;
    }
}
