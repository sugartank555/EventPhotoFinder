using System.Net;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    private async Task<HttpResponseMessage> LoginAccountAsync(string returnUrl, string password = "original-password-123", bool json = false)
    {
        _client.DefaultRequestHeaders.Remove("X-Anonymous");
        _client.DefaultRequestHeaders.Add("X-Anonymous", "true");
        var page = await _client.GetAsync("/TaiKhoan/DangNhap");
        var html = await page.Content.ReadAsStringAsync();
        var token = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        Assert.NotEmpty(token);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/TaiKhoan/DangNhap")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Email"] = "a@example.test", ["MatKhau"] = password,
                ["ReturnUrl"] = returnUrl, ["__RequestVerificationToken"] = token
            })
        };
        request.Headers.Add("Cookie", SharedCookies(page));
        if (json) request.Headers.Accept.ParseAdd("application/json");
        request.Headers.TryAddWithoutValidation("User-Agent", "Mozilla/5.0 (iPhone; CPU iPhone OS 18_0 like Mac OS X) AppleWebKit/605.1.15 Version/18.0 Mobile/15E148 Safari/604.1");
        return await _client.SendAsync(request);
    }

    [Theory]
    [InlineData("/Photographer/Album?trang=2", "/Photographer/Album?trang=2")]
    [InlineData("https://outside.example/login", "/Photographer")]
    public async Task FetchLoginReturnsLocalDestinationAndSetsAuthenticationCookie(string returnUrl, string expected)
    {
        var response = await LoginAccountAsync(returnUrl, json: true);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType!.MediaType);
        using var json = System.Text.Json.JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(expected, json.RootElement.GetProperty("redirectUrl").GetString());
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), x => x.StartsWith(".AspNetCore.Cookies="));
        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    [Fact]
    public async Task FetchLoginRejectsInvalidPasswordWithoutReturningCredentialsAndPageIsNotCached()
    {
        var response = await LoginAccountAsync("", "wrong-secret-password", true);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadAsStringAsync();
        using var json = System.Text.Json.JsonDocument.Parse(body);
        Assert.NotEmpty(json.RootElement.GetProperty("errors").EnumerateArray());
        Assert.DoesNotContain("wrong-secret-password", body);
        var page = await _client.GetAsync("/TaiKhoan/DangNhap");
        Assert.True(page.Headers.CacheControl!.NoStore);
        Assert.Contains("data-login-form", await page.Content.ReadAsStringAsync());
    }

    [Theory]
    [InlineData("/Photographer/Album?trang=2&timKiem=anh", "/Photographer/Album?trang=2&timKiem=anh")]
    [InlineData("https://outside.example/login", "/Photographer")]
    [InlineData("//outside.example/login", "/Photographer")]
    public async Task AccountPostRedirectHasHtmlBodyAndValidAuthenticationCookie(string returnUrl, string expected)
    {
        var response = await LoginAccountAsync(returnUrl);
        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);
        Assert.Equal(expected, response.Headers.Location!.OriginalString);
        Assert.Equal("text/html", response.Content.Headers.ContentType!.MediaType);
        Assert.Equal("utf-8", response.Content.Headers.ContentType.CharSet);
        Assert.Null(response.Content.Headers.ContentDisposition);
        Assert.True(response.Headers.CacheControl!.NoStore);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("<!doctype html>", html);
        Assert.Contains("href=\"" + System.Text.Encodings.Web.HtmlEncoder.Default.Encode(expected) + "\"", html);
        Assert.DoesNotContain("outside.example", html);

        var auth = response.Headers.GetValues("Set-Cookie").Single(x => x.StartsWith(".AspNetCore.Cookies="));
        Assert.Contains("httponly", auth.ToLowerInvariant());
        var value = auth.Split(';')[0][".AspNetCore.Cookies=".Length..];
        var options = _server.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>().Get(CookieAuthenticationDefaults.AuthenticationScheme);
        var ticket = options.TicketDataFormat.Unprotect(WebUtility.UrlDecode(value));
        Assert.NotNull(ticket);
        Assert.True(ticket.Principal.Identity!.IsAuthenticated);
        Assert.Equal("1", ticket.Principal.FindFirstValue(ClaimTypes.NameIdentifier));
    }

    [Fact]
    public async Task LogoutExpiresCookieAndReturnsTypedGetRedirect()
    {
        var login = await LoginAccountAsync("");
        Assert.Equal(HttpStatusCode.SeeOther, login.StatusCode);
        _client.DefaultRequestHeaders.Remove("X-Anonymous");
        var response = await PostAsync("/TaiKhoan/DangXuat");
        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);
        Assert.Equal("/TaiKhoan/DangNhap", response.Headers.Location!.OriginalString);
        Assert.Equal("text/html", response.Content.Headers.ContentType!.MediaType);
        Assert.Null(response.Content.Headers.ContentDisposition);
        Assert.Contains("Tiếp tục", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), x => x.StartsWith(".AspNetCore.Cookies=;") && x.Contains("1970"));
    }

    [Fact]
    public async Task FailedLoginRemainsHtmlAndCsrfIsRequired()
    {
        var response = await LoginAccountAsync("", "wrong-password");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType!.MediaType);
        Assert.Contains("Email hoặc mật khẩu không đúng", WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync()));
        Assert.Null(response.Headers.Location);
        Assert.Equal(HttpStatusCode.BadRequest, (await _client.PostAsync("/TaiKhoan/DangNhap", new FormUrlEncodedContent(new Dictionary<string, string> { ["Email"] = "a@example.test", ["MatKhau"] = "original-password-123" }))).StatusCode);
    }
}
