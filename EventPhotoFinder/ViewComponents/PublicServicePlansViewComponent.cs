using System.Data.Common;
using EventPhotoFinder.Data;
using EventPhotoFinder.ViewModels;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace EventPhotoFinder.ViewComponents;

public sealed class PublicServicePlansViewComponent(UngDungDbContext db, ILogger<PublicServicePlansViewComponent> logger) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        // A public catalog exposes only package descriptions/limits, never studio subscriptions.
        // Bound the lookup so an unavailable database cannot stall the whole homepage.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted);
        timeout.CancelAfter(TimeSpan.FromSeconds(2));
        try
        {
            var plans = await db.GoiDichVus.AsNoTracking()
                .Where(plan => plan.DangHoatDong)
                .OrderBy(plan => plan.SoAlbumToiDaMoiThang).ThenBy(plan => plan.Id)
                .Select(plan => new PublicServicePlan(plan.TenGoi, plan.MoTa, plan.SoAlbumToiDaMoiThang,
                    plan.SoAnhToiDaMoiAlbum, plan.SoNgayLuuToiDa, plan.ChoPhepTimKhuonMat,plan.GiaDichVu,plan.SoNgayHieuLuc,
                    plan.DungLuongToiDaBytes,plan.SoAlbumHoatDongToiDa,plan.SoAnhQuetKhuonMatMoiThang,plan.SoLuotTimKhuonMatMoiThang,plan.Id))
                .ToListAsync(timeout.Token);
            return View(new PublicServicePlansViewModel { Plans = plans });
        }
        catch (OperationCanceledException) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            logger.LogWarning("Public service plan lookup timed out; rendering the homepage fallback.");
        }
        catch (DbException)
        {
            logger.LogWarning("Public service plans are temporarily unavailable; rendering the homepage fallback.");
        }
        return View(new PublicServicePlansViewModel { Unavailable = true });
    }
}
