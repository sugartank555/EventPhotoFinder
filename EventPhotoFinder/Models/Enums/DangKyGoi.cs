
using EventPhotoFinder.Models.Enums;

namespace EventPhotoFinder.Models;

public class DangKyGoi
{
    [System.ComponentModel.DataAnnotations.MaxLength(8000)]
    public string? CauHinhGoi { get; set; }
    public int Id { get; set; }

    public int StudioId { get; set; }

    public Studio Studio { get; set; } = null!;

    public int GoiDichVuId { get; set; }

    public GoiDichVu GoiDichVu { get; set; }
        = null!;

    public DateTime NgayBatDau { get; set; }
        = DateTime.UtcNow;

    public DateTime NgayHetHan { get; set; }

    public TrangThaiDangKyGoi TrangThai { get; set; }
        = TrangThaiDangKyGoi.HoatDong;

    public DateTime NgayTao { get; set; }
        = DateTime.UtcNow;
}
