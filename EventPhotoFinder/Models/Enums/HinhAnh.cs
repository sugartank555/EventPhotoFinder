
using System.ComponentModel.DataAnnotations;
using EventPhotoFinder.Models.Enums;

namespace EventPhotoFinder.Models;

public class HinhAnh
{
    public int Id { get; set; }

    public int AlbumId { get; set; }

    public Album Album { get; set; } = null!;

    [Required, MaxLength(200)]
    public string MaTepDrive { get; set; }
        = string.Empty;

    [MaxLength(500)]
    public string? KhoaTaiNguyenDrive { get; set; }

    [Required, MaxLength(500)]
    public string TenTepGoc { get; set; }
        = string.Empty;

    [Required, MaxLength(100)]
    public string LoaiTep { get; set; }
        = string.Empty;

    public long KichThuocTep { get; set; }

    public DateTime? NgaySuaNguon { get; set; }

    [MaxLength(200)]
    public string? MaKiemTraNguon { get; set; }

    [MaxLength(200)]
    public string? PhienBanNguon { get; set; }

    [MaxLength(1000)]
    public string? DuongDanAnhNho { get; set; }

    [MaxLength(1000)]
    public string? DuongDanAnhXemTruoc { get; set; }

    public int ChieuRong { get; set; }

    public int ChieuCao { get; set; }

    public int SoKhuonMat { get; set; }

    public TrangThaiXuLy TrangThaiNhapAnh { get; set; }
        = TrangThaiXuLy.ChoXuLy;

    public TrangThaiXuLy TrangThaiNhanDien { get; set; }
        = TrangThaiXuLy.ChoXuLy;

    [MaxLength(100)]
    public string? MaLoi { get; set; }

    [MaxLength(2000)]
    public string? NoiDungLoi { get; set; }

    public DateTime NgayTao { get; set; }
        = DateTime.UtcNow;

    public DateTime? NgayXuLy { get; set; }

    public ICollection<KhuonMatAnh> DanhSachKhuonMat
    { get; set; } = new List<KhuonMatAnh>();
}
