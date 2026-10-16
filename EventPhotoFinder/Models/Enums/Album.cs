
using System.ComponentModel.DataAnnotations;
using EventPhotoFinder.Models.Enums;

namespace EventPhotoFinder.Models;

public class Album
{
    public int Id { get; set; }

    public int StudioId { get; set; }

    public Studio Studio { get; set; } = null!;

    [Required, MaxLength(200)]
    public string TenAlbum { get; set; }
        = string.Empty;

    [MaxLength(2000)]
    public string? MoTa { get; set; }

    public DateTime NgayDienRa { get; set; }

    [Required, MaxLength(200)]
    public string MaThuMucDrive { get; set; }
        = string.Empty;

    [Required, MaxLength(2000)]
    public string LinkThuMucDrive { get; set; }
        = string.Empty;

    [MaxLength(500)]
    public string? KhoaTaiNguyenDrive { get; set; }

    public string? ThuMucDriveDaChonJson { get; set; }

    public int? AnhBiaId { get; set; }

    public HinhAnh? AnhBia { get; set; }

    [Required, MaxLength(128)]
    public string MaChiaSeMaHoa { get; set; }
        = string.Empty;

    public string? MaChiaSeBaoVe { get; set; }

    [MaxLength(80)]
    public string? DuoiLinkChiaSe { get; set; }

    public string? MatKhauAlbumMaHoa { get; set; }

    public bool ChoPhepTaiAnh { get; set; } = true;

    public bool ChoPhepXemTatCaAnh { get; set; } = true;

    public DateTime NgayHetHan { get; set; }

    public TrangThaiAlbum TrangThai { get; set; }
        = TrangThaiAlbum.BanNhap;

    public DateTime NgayTao { get; set; }
        = DateTime.UtcNow;

    public DateTime NgayCapNhat { get; set; }
        = DateTime.UtcNow;

    public ICollection<HinhAnh> DanhSachAnh { get; set; }
        = new List<HinhAnh>();

    public ICollection<CongViecNen> DanhSachCongViec
    { get; set; } = new List<CongViecNen>();
}

