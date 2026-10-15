
using System.ComponentModel.DataAnnotations;

namespace EventPhotoFinder.Models;

public class GoiDichVu
{
    public int Id { get; set; }

    [Required, MaxLength(100)]
    public string TenGoi { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string? MoTa { get; set; }

    [Range(0, int.MaxValue)]
    public int SoAlbumToiDaMoiThang { get; set; }

    [Range(0, int.MaxValue)]
    public int SoAnhToiDaMoiAlbum { get; set; }

    [Range(1, int.MaxValue)]
    public int SoNgayLuuToiDa { get; set; }

    public bool ChoPhepTimKhuonMat { get; set; }

    public bool DangHoatDong { get; set; } = true;
    [Range(typeof(decimal), "0", "999999999999999999")]
    public decimal? GiaDichVu { get; set; }
    [Range(1, 3650)] public int SoNgayHieuLuc { get; set; } = 30;
    [Range(typeof(long), "0", "9223372036854775807")] public long? DungLuongToiDaBytes { get; set; }
    [Range(0, int.MaxValue)] public int? SoAlbumHoatDongToiDa { get; set; }
    [Range(0, int.MaxValue)] public int? SoAnhQuetKhuonMatMoiThang { get; set; }
    [Range(0, int.MaxValue)] public int? SoLuotTimKhuonMatMoiThang { get; set; }

    public ICollection<DangKyGoi> DanhSachDangKyGoi
    { get; set; } = new List<DangKyGoi>();
}
