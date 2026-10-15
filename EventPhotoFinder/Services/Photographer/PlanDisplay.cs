using System.Globalization;
namespace EventPhotoFinder.Services.Photographer;

public static class PlanDisplay
{
    private static readonly CultureInfo Culture=CultureInfo.GetCultureInfo("vi-VN");
    public static string Count(int? count)=>count?.ToString("N0",Culture)??"Không giới hạn";
    public static string Storage(long? bytes)=>bytes.HasValue?(bytes.Value/1073741824m).ToString("0.##",Culture)+" GiB":"Không giới hạn";
    public static string Price(decimal? price)=>price.HasValue?price.Value==0?"Miễn phí":price.Value.ToString("N0",Culture)+" ₫":"Liên hệ báo giá";
}
