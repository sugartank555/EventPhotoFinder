
using System.ComponentModel.DataAnnotations;

namespace EventPhotoFinder.Models;

public class Studio
{
    public bool DaDoiSoatDungLuong { get; set; } = true;
    public int Id { get; set; }

    [Required, MaxLength(150)]
    public string TenStudio { get; set; }
        = string.Empty;

    [MaxLength(500)]
    public string? ThongTinLienHe { get; set; }

    [MaxLength(500)]
    public string? DuongDanLogo { get; set; }

    public int NguoiDungId { get; set; }

    public NguoiDung NguoiDung { get; set; }
        = null!;

    public DateTime NgayTao { get; set; }
        = DateTime.UtcNow;

    public ICollection<Album> DanhSachAlbum { get; set; }
        = new List<Album>();

    public ICollection<DangKyGoi> DanhSachDangKyGoi
    { get; set; } = new List<DangKyGoi>();
}
