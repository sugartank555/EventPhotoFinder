
using System.ComponentModel.DataAnnotations;

namespace EventPhotoFinder.Models;

public class KhuonMatAnh
{
    public long Id { get; set; }

    public int HinhAnhId { get; set; }

    public HinhAnh HinhAnh { get; set; } = null!;

    public float ToaDoX { get; set; }

    public float ToaDoY { get; set; }

    public float ChieuRongKhuonMat { get; set; }

    public float ChieuCaoKhuonMat { get; set; }

    [Required]
    public byte[] VectorKhuonMat { get; set; }
        = Array.Empty<byte>();

    public int SoChieuVector { get; set; }

    [Required, MaxLength(150)]
    public string TenModel { get; set; }
        = string.Empty;

    [Required, MaxLength(100)]
    public string PhienBanModel { get; set; }
        = string.Empty;

    [Required, MaxLength(100)]
    public string PhienBanQuyTrinh { get; set; }
        = string.Empty;

    public float? DiemChatLuong { get; set; }

    public bool ConHieuLuc { get; set; } = true;

    public DateTime NgayTao { get; set; }
        = DateTime.UtcNow;
}
