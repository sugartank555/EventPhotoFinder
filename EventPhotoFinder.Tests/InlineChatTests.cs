using System.Net;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Fact]
    public async Task HomepageEmbedsTheExistingSocketConversationForAuthenticatedPhotographer()
    {
        var html = WebUtility.HtmlDecode(await _client.GetStringAsync("/"));
        Assert.Contains("data-inline-chat-open", html);
        Assert.Contains("data-inline-chat-panel hidden", html);
        Assert.Contains("data-chat data-admin=\"false\"", html);
        Assert.Contains("data-hub-url=\"/hubs/chat\"", html);
        Assert.Contains("id=\"chat-content\"", html);
        Assert.Contains("chat-connection-lifecycle.js", html);
        Assert.Contains("/js/chat.js", html);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(html, "id=\"chat-form\""));
    }

    [Fact]
    public async Task AnonymousHomepageShowsInlineSignInWithoutCreatingAnUnauthorizedSocket()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/");
        request.Headers.Add("X-Anonymous", "1");
        var response = await _client.SendAsync(request); response.EnsureSuccessStatusCode();
        var html = WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("data-inline-chat-panel hidden", html);
        Assert.Contains("Đăng nhập để chat", html);
        Assert.DoesNotContain("id=\"chat-form\"", html);
        Assert.DoesNotContain("/js/chat.js", html);
    }
}
