using EventPhotoFinder.Data;
using EventPhotoFinder.Options;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace EventPhotoFinder.Services.Chat;

public sealed class ChatEmailProcessor(UngDungDbContext db, IChatEmailSender sender,
    IOptions<ChatEmailOptions> options, ILogger<ChatEmailProcessor> logger)
{
    public async Task<bool> ProcessNextAsync(CancellationToken ct)
    {
        if (!options.Value.Enabled) return false;
        var now = DateTime.UtcNow;
        var next = await db.TinNhanChats.AsNoTracking().Where(x => x.EmailChoGui && !x.TuQuanTriVien &&
            x.EmailSoLanThu < 10 && (x.EmailThuLaiLuc == null || x.EmailThuLaiLuc <= now))
            .OrderBy(x => x.Id).Select(x => new { x.Id, x.ThoAnhId }).FirstOrDefaultAsync(ct);
        if (next == null) return false;
        var batch = await db.TinNhanChats.AsNoTracking().Where(x => x.EmailChoGui && !x.TuQuanTriVien &&
            x.ThoAnhId == next.ThoAnhId && x.EmailSoLanThu < 10 && (x.EmailThuLaiLuc == null || x.EmailThuLaiLuc <= now))
            .OrderBy(x => x.Id).Take(100).Select(x => new { x.Id, x.NoiDung, x.NgayGui, x.EmailSoLanThu,
                x.NguoiGui.HoTen, x.NguoiGui.Email }).ToListAsync(ct);
        var ids = batch.Select(x => x.Id).ToArray();
        var rows = db.TinNhanChats.Where(x => ids.Contains(x.Id) && x.EmailChoGui);
        var lastSent = await db.TinNhanChats.Where(x => x.ThoAnhId == next.ThoAnhId && x.EmailDaGuiLuc != null)
            .MaxAsync(x => x.EmailDaGuiLuc, ct);
        if (lastSent?.AddMinutes(options.Value.CooldownMinutes) is DateTime readyAt && readyAt > now)
        {
            await rows.ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailThuLaiLuc, readyAt), ct);
            return true;
        }
        var latest = batch[^1];
        try
        {
            // Persist attempts before sending so a restart cannot reset the retry limit.
            await rows.ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailSoLanThu, x => x.EmailSoLanThu + 1)
                .SetProperty(x => x.EmailThuLaiLuc, now.AddMinutes(2)), ct);
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
            deadline.CancelAfter(TimeSpan.FromSeconds(45));
            await sender.SendAsync(new(latest.Id, latest.HoTen, latest.Email,
                latest.NoiDung.Length > 300 ? latest.NoiDung[..300] + "…" : latest.NoiDung, batch.Count, latest.NgayGui), deadline.Token);
            await rows.ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailChoGui, false)
                .SetProperty(x => x.EmailDaGuiLuc, DateTime.UtcNow).SetProperty(x => x.EmailThuLaiLuc, (DateTime?)null), ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested) { throw; }
        catch (Exception ex)
        {
            var attempts = batch.Max(x => x.EmailSoLanThu) + 1;
            var retryAt = DateTime.UtcNow.AddMinutes(Math.Min(60, Math.Pow(2, Math.Min(attempts, 6))));
            await rows.ExecuteUpdateAsync(s => s.SetProperty(x => x.EmailThuLaiLuc, retryAt), ct);
            // Do not log SMTP credentials, message text, or recipient email addresses.
            logger.LogWarning("Gửi email chat cho tin {MessageId} thất bại ({ErrorType}), lần {Attempt}/10.", latest.Id, ex.GetType().Name, attempts);
        }
        return true;
    }
}

public sealed class ChatEmailWorker(IServiceScopeFactory scopes, ILogger<ChatEmailWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            try
            {
                using var scope = scopes.CreateScope();
                if (await scope.ServiceProvider.GetRequiredService<ChatEmailProcessor>().ProcessNextAsync(ct)) continue;
            }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError("Không xử lý được email chat ({ErrorType}).", ex.GetType().Name); }
            try { await Task.Delay(TimeSpan.FromSeconds(10), ct); }
            catch (OperationCanceledException) when (ct.IsCancellationRequested) { break; }
        }
    }
}
