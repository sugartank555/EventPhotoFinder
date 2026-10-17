using System.ComponentModel.DataAnnotations;
using EventPhotoFinder.Models;

namespace EventPhotoFinder.ViewModels;

public sealed class PlanRegistrationForm
{
    [Range(1, int.MaxValue)] public int GoiDichVuId { get; set; }
    public CachApDungGoi CachApDung { get; set; }
    [MaxLength(1000)] public string? GhiChu { get; set; }
    public bool DongY { get; set; }
    public GoiDichVu? Goi { get; set; }
}
