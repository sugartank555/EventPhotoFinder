
using System.ComponentModel.DataAnnotations;
using EventPhotoFinder.Models.Enums;

namespace EventPhotoFinder.Models;

public class NguoiDung
{
    public int Id { get; set; }

    [Required, MaxLength(150)]
    public string HoTen { get; set; } = string.Empty;

    [Required, EmailAddress, MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [Required]
    public string MatKhauMaHoa { get; set; }
        = string.Empty;

    public VaiTroNguoiDung VaiTro { get; set; }
        = VaiTroNguoiDung.ThoAnh;

    public bool DangHoatDong { get; set; } = true;

    public DateTime NgayTao { get; set; }
        = DateTime.UtcNow;

    public DateTime? LanDangNhapCuoi { get; set; }

    public int PhienBanXacThuc { get; set; } = 1;

    public Studio? Studio { get; set; }
}
