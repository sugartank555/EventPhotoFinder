using EventPhotoFinder.Services.Storage;
using EventPhotoFinder.Services.FaceRecognition;
using EventPhotoFinder.Services.GoogleDrive;
using EventPhotoFinder.Options;
using EventPhotoFinder.Services.Photographer;

using EventPhotoFinder.Data;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.EntityFrameworkCore;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);
// Production configuration stays outside the published website directory.
var productionConfigFile=Environment.GetEnvironmentVariable("EVENTPHOTO_CONFIG_FILE");
if(!string.IsNullOrWhiteSpace(productionConfigFile))builder.Configuration.AddJsonFile(productionConfigFile,optional:false,reloadOnChange:false);
if(builder.Configuration.GetValue<int?>("Https:Port") is int httpsPort)builder.Services.AddHttpsRedirection(o=>o.HttpsPort=httpsPort);
var keyDirectory=builder.Configuration["DataProtection:KeyDirectory"];
if(!string.IsNullOrWhiteSpace(keyDirectory)){
    Directory.CreateDirectory(keyDirectory);
    var protection=builder.Services.AddDataProtection().SetApplicationName("EventPhotoFinder").PersistKeysToFileSystem(new DirectoryInfo(keyDirectory));
    if(OperatingSystem.IsWindows())protection.ProtectKeysWithDpapi(protectToLocalMachine:true);
}

// ========================================
// 1. CẤU HÌNH MVC
// ========================================
builder.Services.AddControllersWithViews();
builder.Services.AddOptions<WebsiteOptions>().Bind(builder.Configuration.GetSection("Website"))
    .Validate(o=>o.IsValid(),"Website: email hợp lệ và URL hỗ trợ HTTPS.").ValidateOnStart();
var trustedProxy=builder.Configuration.GetSection("TrustedProxy").Get<TrustedProxyOptions>() ?? new();
builder.Services.Configure<Microsoft.AspNetCore.Builder.ForwardedHeadersOptions>(trustedProxy.Apply);
builder.Services.AddSignalR(options => options.MaximumReceiveMessageSize = 16 * 1024);
builder.Services.AddScoped<EventPhotoFinder.Services.Chat.ChatService>();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddSingleton<EventPhotoFinder.Services.Chat.ChatPresence>();
builder.Services.AddOptions<ChatEmailOptions>().Bind(builder.Configuration.GetSection("ChatEmail"))
    .Validate(options => options.IsValid(), "ChatEmail: kiểm tra SMTP, địa chỉ gửi/nhận và PublicBaseUrl HTTPS.").ValidateOnStart();
builder.Services.AddScoped<EventPhotoFinder.Services.Chat.IChatEmailSender, EventPhotoFinder.Services.Chat.ChatEmailSender>();
builder.Services.AddScoped<EventPhotoFinder.Services.Chat.ChatEmailProcessor>();
builder.Services.AddHostedService<EventPhotoFinder.Services.Chat.ChatEmailWorker>();
builder.Services.AddSingleton<Microsoft.AspNetCore.SignalR.IUserIdProvider, EventPhotoFinder.Services.Chat.ChatUserIdProvider>();
builder.Services.Configure<PhotographerOptions>(builder.Configuration.GetSection("Photographer"));
builder.Services.AddScoped<PhotographerAlbumService>();
builder.Services.AddScoped<PlanRegistrationService>();
builder.Services.AddScoped<StorageQuotaService>();
builder.Services.AddScoped<ShareLinkService>();
builder.Services.AddScoped<EventPhotoFinder.Services.Sharing.SharedAlbumAccess>();
builder.Services.AddSingleton<EventPhotoFinder.Services.FaceRecognition.PhotoResultStore>();
builder.Services.AddRateLimiter(rate=>{
    rate.RejectionStatusCode=429;
    EventPhotoFinder.Services.AccountRateLimits.Configure(rate);
    rate.AddPolicy("visitor-actions",context=>System.Threading.RateLimiting.RateLimitPartition.GetFixedWindowLimiter(context.Connection.RemoteIpAddress?.ToString()??"local",_=>new System.Threading.RateLimiting.FixedWindowRateLimiterOptions{PermitLimit=10,Window=TimeSpan.FromMinutes(1),QueueLimit=0}));
});
builder.Services.Configure<R2Options>(builder.Configuration.GetSection("R2"));
builder.Services.AddSingleton<IRemotePhotoStore,R2PhotoStore>();
builder.Services.AddSingleton<PrivatePhotoStorage>();
builder.Services.Configure<GoogleDriveOptions>(builder.Configuration.GetSection("GoogleDrive"));
builder.Services.AddHttpClient<IGoogleDriveClient, GoogleDriveClient>(http => http.Timeout = Timeout.InfiniteTimeSpan)
    .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
builder.Services.AddSingleton<PhotoWorkLimiter>();
builder.Services.AddSingleton<DrivePreviewStorage>();
builder.Services.AddScoped<DriveImportService>();
builder.Services.AddScoped<DriveOriginalService>();
builder.Services.AddScoped<DisplayPhotoService>();
builder.Services.AddHostedService<DriveImportWorker>();
builder.Services.AddScoped<AlbumCleanupService>();
builder.Services.AddHostedService<AlbumCleanupWorker>();
builder.Services.Configure<FaceRecognitionOptions>(builder.Configuration.GetSection("FaceRecognition"));
builder.Services.AddSingleton<IFaceEngine, OpenCvFaceEngine>();
builder.Services.AddScoped<FaceIndexService>();
builder.Services.AddHostedService<FaceIndexWorker>();
builder.Services.AddScoped<ValidatedCookieEvents>();

// ========================================
// 2. KẾT NỐI SQL SERVER
// ========================================
var connectionString = builder.Configuration
    .GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException(
        "Chua cau hinh DefaultConnection!");

builder.Services.AddDbContext<UngDungDbContext>(options =>
{
    options.UseSqlServer(connectionString);
});

// ========================================
// 3. CẤU HÌNH COOKIE AUTHENTICATION
// KHÔNG SỬ DỤNG ASP.NET CORE IDENTITY
// ========================================
builder.Services
    .AddAuthentication(
        CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        // Đường dẫn đăng nhập
        options.EventsType = typeof(ValidatedCookieEvents);
        options.LoginPath = "/TaiKhoan/DangNhap";

        // Trang không có quyền truy cập
        options.AccessDeniedPath = "/TaiKhoan/TuChoiTruyCap";

        // Tên Cookie
        options.Cookie.Name = "EventPhotoFinder.Auth";

        // Bảo mật Cookie
        options.Cookie.HttpOnly = true;
        options.Cookie.SecurePolicy =
            CookieSecurePolicy.Always;

        options.Cookie.SameSite = SameSiteMode.Lax;

        // Thời gian đăng nhập
        options.ExpireTimeSpan = TimeSpan.FromHours(2);

        // Gia hạn khi người dùng hoạt động
        options.SlidingExpiration = true;
    });

// ========================================
// 4. CẤU HÌNH PHÂN QUYỀN
// ========================================
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy("ChiQuanTriVien", policy =>
        policy.RequireRole("QuanTriVien"));

    options.AddPolicy("ChiThoAnh", policy =>
        policy.RequireRole("ThoAnh"));
});

// ========================================
// 5. BUILD APPLICATION
// ========================================
var app = builder.Build();

// ========================================
// 6. XỬ LÝ LỖI
// ========================================
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// ========================================
// 7. MIDDLEWARE
// ========================================
if(trustedProxy.Enabled)app.UseForwardedHeaders();
if (!app.Environment.IsDevelopment())
{
    app.Use(async (context, next) =>
    {
        var site = context.RequestServices.GetRequiredService<Microsoft.Extensions.Options.IOptions<PhotographerOptions>>().Value;
        var location = EventPhotoFinder.Services.PublicWebsite.RedirectLocation(context.Request, site);
        if (location != null)
        {
            context.Response.Redirect(location, permanent: true);
            return;
        }
        await next();
    });
}
app.UseHttpsRedirection();
app.Use(async(context,next)=>{
    EventPhotoFinder.Services.ResponseSecurity.Apply(context);
    await next();
});

app.UseStaticFiles();

app.UseRouting();
app.UseRateLimiter();

// Xác thực người dùng
app.UseAuthentication();

// Kiểm tra quyền truy cập
app.UseAuthorization();

// Cookie-authenticated chat is restricted to this site's browser origin.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/hubs/chat"))
    {
        var origin = context.Request.Headers.Origin.ToString();
        if (!string.IsNullOrEmpty(origin) && (!Uri.TryCreate(origin, UriKind.Absolute, out var uri) ||
            !string.Equals(uri.Authority, context.Request.Host.Value, StringComparison.OrdinalIgnoreCase) ||
            !string.Equals(uri.Scheme, context.Request.Scheme, StringComparison.OrdinalIgnoreCase)))
        { context.Response.StatusCode = 403; return; }
        if (context.Request.Path.Value?.EndsWith("/negotiate", StringComparison.OrdinalIgnoreCase) == true &&
            HttpMethods.IsPost(context.Request.Method) && context.User.Identity?.IsAuthenticated == true)
        {
            try { await context.RequestServices.GetRequiredService<Microsoft.AspNetCore.Antiforgery.IAntiforgery>().ValidateRequestAsync(context); }
            catch (Microsoft.AspNetCore.Antiforgery.AntiforgeryValidationException)
            { context.Response.StatusCode = 400; return; }
        }
    }
    await next();
});
app.MapHub<EventPhotoFinder.Hubs.ChatHub>("/hubs/chat", options => options.CloseOnAuthenticationExpiration = true);
app.MapHub<EventPhotoFinder.Hubs.DriveFolderHub>("/hubs/drive-folder", options => options.CloseOnAuthenticationExpiration = true);
app.MapHub<EventPhotoFinder.Hubs.ProcessingHub>("/hubs/processing", options => options.CloseOnAuthenticationExpiration = true);

// ========================================
// 8. ROUTING CHO AREAS
// ========================================
app.MapControllerRoute(
    name: "Areas",
    pattern: "{area:exists}/{controller=BangDieuKhien}/{action=Index}/{id?}");

// ========================================
// 9. ROUTING MVC MẶC ĐỊNH
// ========================================
app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

// ========================================
// 10. CHẠY WEBSITE

// ========================================
// KHOI TAO TAI KHOAN ADMIN DAU TIEN
// ========================================

if(args.Contains("--create-admin",StringComparer.OrdinalIgnoreCase))
{
    Console.Write("Email admin: ");
    var adminEmail=Console.ReadLine()?.Trim();
    if(string.IsNullOrWhiteSpace(adminEmail) || !new System.ComponentModel.DataAnnotations.EmailAddressAttribute().IsValid(adminEmail))throw new InvalidOperationException("Email admin khong hop le.");
    Console.Write("Mat khau admin (toi thieu 12 ky tu, khong hien tren man hinh): ");
    var adminPassword=new System.Text.StringBuilder();
    while(true){var key=Console.ReadKey(intercept:true);if(key.Key==ConsoleKey.Enter)break;if(key.Key==ConsoleKey.Backspace){if(adminPassword.Length>0)adminPassword.Length--;continue;}if(!char.IsControl(key.KeyChar))adminPassword.Append(key.KeyChar);}
    Console.WriteLine();
    builder.Configuration["AdminSeed:Email"]=adminEmail;
    builder.Configuration["AdminSeed:Password"]=adminPassword.ToString();
    try{await DuLieuKhoiTao.TaoAdminAsync(app.Services);Console.WriteLine("Admin da duoc tao, hoac da co admin truoc do. Lenh nay khong doi mat khau tai khoan da ton tai.");}
    finally{builder.Configuration["AdminSeed:Password"]=null;adminPassword.Clear();}
    return;
}
if (app.Environment.IsDevelopment())
{
    await DuLieuKhoiTao.TaoAdminAsync(
        app.Services);
}

app.Run();

// ========================================






