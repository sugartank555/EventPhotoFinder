using System.ComponentModel.DataAnnotations;
using System.Net;
using System.Text.RegularExpressions;
using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed partial class PhotographerTests
{
    [Theory]
    [InlineData("a long passphrase")]
    [InlineData("123456789012")]
    [InlineData("mật khẩu tự chọn")]
    public async Task RegistrationAcceptsLongPasswordAndStoresHash(string password)
    {
        _client.DefaultRequestHeaders.Add("X-Anonymous", "true");
        var page = await _client.GetAsync("/TaiKhoan/DangKy");
        var html = await page.Content.ReadAsStringAsync();
        Assert.Contains("minlength=\"12\"", html);
        var csrf = WebUtility.HtmlDecode(Regex.Match(html, "name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"").Groups[1].Value);
        Assert.NotEmpty(csrf);
        using var request = new HttpRequestMessage(HttpMethod.Post, "/TaiKhoan/DangKy")
        {
            Content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["__RequestVerificationToken"] = csrf,
                ["HoTen"] = "Người dùng mới",
                ["TenStudio"] = "CD Studio",
                ["Email"] = "new-user@example.test",
                ["MatKhau"] = password,
                ["XacNhanMatKhau"] = password
            })
        };
        request.Headers.Add("Cookie", SharedCookies(page));
        var response = await _client.SendAsync(request);
        Assert.Equal(HttpStatusCode.SeeOther, response.StatusCode);
        Assert.Equal("/TaiKhoan/DangNhap", response.Headers.Location!.OriginalString);
        using var scope = _server.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
        var user = await db.NguoiDungs.SingleAsync(u => u.Email == "new-user@example.test");
        Assert.NotEqual(password, user.MatKhauMaHoa);
        Assert.NotEqual(PasswordVerificationResult.Failed,
            new PasswordHasher<NguoiDung>().VerifyHashedPassword(user, user.MatKhauMaHoa, password));
        Assert.True(await db.Studios.AnyAsync(s => s.NguoiDungId == user.Id));
    }
}

public sealed class RegistrationValidationTests
{
    [Theory]
    [InlineData("a")]
    [InlineData("12345678901")]
    public void ShortPasswordsAreRejected(string password)
    {
        var model = new DangKyViewModel { HoTen="Người dùng", TenStudio="CD", Email="user@example.test", MatKhau=password, XacNhanMatKhau=password };
        var errors = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(model, new ValidationContext(model), errors, true));
        Assert.Contains(errors, error => error.MemberNames.Contains("MatKhau"));
    }
    [Theory]
    [InlineData("", "", "MatKhau")]
    [InlineData("a", "b", "XacNhanMatKhau")]
    public void EmptyAndMismatchedPasswordsAreRejected(string password, string confirmation, string field)
    {
        var model = new DangKyViewModel { HoTen="Người dùng", TenStudio="CD", Email="user@example.test", MatKhau=password, XacNhanMatKhau=confirmation };
        var errors = new List<ValidationResult>();
        Assert.False(Validator.TryValidateObject(model, new ValidationContext(model), errors, true));
        Assert.Contains(errors, error => error.MemberNames.Contains(field));
    }
}
