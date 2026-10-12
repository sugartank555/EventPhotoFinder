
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

    public ICollection<DangKyGoi> DanhSachDangKyGoi
    { get; set; } = new List<DangKyGoi>();
}
