using EventPhotoFinder.Data;
using EventPhotoFinder.Models;
using EventPhotoFinder.ViewComponents;
using EventPhotoFinder.ViewModels;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewComponents;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Xunit;

namespace EventPhotoFinder.Tests;

public sealed class PublicServicePlansTests
{
    private static PublicServicePlansViewComponent Component(UngDungDbContext db, CancellationToken request = default) => new(db, NullLogger<PublicServicePlansViewComponent>.Instance)
    {
        ViewComponentContext = new ViewComponentContext
        {
            ViewContext = new ViewContext
            {
                HttpContext = new DefaultHttpContext { RequestAborted = request },
                ViewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary())
            }
        }
    };

    private static async Task<PublicServicePlansViewModel> ReadAsync(UngDungDbContext db)
    {
        var view = Assert.IsType<ViewViewComponentResult>(await Component(db).InvokeAsync());
        return Assert.IsType<PublicServicePlansViewModel>(view.ViewData!.Model);
    }

    [Fact]
    public async Task PublicCatalogShowsOnlyActivePlansWithActualLimitsAndNoTracking()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new UngDungDbContext(new DbContextOptionsBuilder<UngDungDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        db.GoiDichVus.AddRange(
            new GoiDichVu { TenGoi = "Published", MoTa = "Current description", SoAlbumToiDaMoiThang = 3, SoAnhToiDaMoiAlbum = 1200, SoNgayLuuToiDa = 30, ChoPhepTimKhuonMat = true },
            new GoiDichVu { TenGoi = "Paused", DangHoatDong = false, SoAlbumToiDaMoiThang = 1, SoNgayLuuToiDa = 7 });
        await db.SaveChangesAsync();
        db.ChangeTracker.Clear();
        var model = await ReadAsync(db);
        Assert.False(model.Unavailable);
        var plan = Assert.Single(model.Plans);
        Assert.Equal("Published", plan.Name);
        Assert.Equal("Current description", plan.Description);
        Assert.Equal(3, plan.AlbumsPerMonth);
        Assert.Equal(1200, plan.PhotosPerAlbum);
        Assert.Equal(30, plan.StorageDays);
        Assert.True(plan.FaceSearch);
        Assert.Empty(db.ChangeTracker.Entries());
        var stored = await db.GoiDichVus.SingleAsync(item => item.TenGoi == "Published");
        stored.DangHoatDong = false;
        await db.SaveChangesAsync();
        Assert.Empty((await ReadAsync(db)).Plans);
    }

    [Fact]
    public async Task EmptyCatalogAndDatabaseFailureHaveDifferentSafeFallbacks()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        await using var db = new UngDungDbContext(new DbContextOptionsBuilder<UngDungDbContext>().UseSqlite(connection).Options);
        await db.Database.EnsureCreatedAsync();
        var empty = await ReadAsync(db);
        Assert.Empty(empty.Plans);
        Assert.False(empty.Unavailable);
        await db.Database.ExecuteSqlRawAsync("DROP TABLE GoiDichVu");
        var unavailable = await ReadAsync(db);
        Assert.Empty(unavailable.Plans);
        Assert.True(unavailable.Unavailable);
    }

    [Fact]
    public async Task AbortedRequestIsNotReportedAsAnEmptyCatalog()
    {
        await using var db = new UngDungDbContext(new DbContextOptionsBuilder<UngDungDbContext>().UseSqlite("Data Source=:memory:").Options);
        using var request = new CancellationTokenSource();
        request.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Component(db, request.Token).InvokeAsync());
    }

    [Fact]
    public async Task HomepageRendersAttendeeSectionAndRealCatalogWithoutInventedPrices()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var root = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../EventPhotoFinder"));
        using var server = new TestServer(new WebHostBuilder().UseContentRoot(root).UseEnvironment("Testing")
            .ConfigureServices(services =>
            {
                services.AddLogging();
                services.AddDbContext<UngDungDbContext>(options => options.UseSqlite(connection));
                services.AddControllersWithViews().AddApplicationPart(typeof(EventPhotoFinder.Controllers.HomeController).Assembly);
            })
            .Configure(app =>
            {
                app.UseRouting();
                app.UseEndpoints(endpoints => endpoints.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}"));
            }));
        using (var scope = server.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<UngDungDbContext>();
            await db.Database.EnsureCreatedAsync();
            db.GoiDichVus.AddRange(
                new GoiDichVu { TenGoi = "Catalog live", SoAlbumToiDaMoiThang = 5, SoAnhToiDaMoiAlbum = 2500, SoNgayLuuToiDa = 45, ChoPhepTimKhuonMat = true },
                new GoiDichVu { TenGoi = "Hidden package", DangHoatDong = false, SoNgayLuuToiDa = 7 });
            await db.SaveChangesAsync();
        }
        using var client = server.CreateClient();
        var response = await client.GetAsync("/");
        response.EnsureSuccessStatusCode();
        var html = System.Net.WebUtility.HtmlDecode(await response.Content.ReadAsStringAsync());
        Assert.Contains("id=\"nguoi-tham-du\"", html);
        Assert.Contains("id=\"goi-dich-vu\"", html);
        Assert.Contains("KHÔNG CẦN ĐĂNG KÝ TÀI KHOẢN", html);
        Assert.Contains("Catalog live", html);
        Assert.DoesNotContain("Hidden package", html);
        Assert.Contains("2.500", html);
        Assert.Contains("45 ngày", html);
        Assert.Contains("Liên hệ báo giá", html);
        Assert.Contains("/TaiKhoan/DangKy", html);
    }
}
