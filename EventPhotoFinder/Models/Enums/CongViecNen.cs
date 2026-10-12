
using System.ComponentModel.DataAnnotations;
using EventPhotoFinder.Models.Enums;

namespace EventPhotoFinder.Models;

public class CongViecNen
{
    public long Id { get; set; }

    public int AlbumId { get; set; }

    public Album Album { get; set; } = null!;

    public int? HinhAnhId { get; set; }

    public HinhAnh? HinhAnh { get; set; }

    public LoaiCongViec LoaiCongViec { get; set; }

    public TrangThaiCongViec TrangThai { get; set; }
        = TrangThaiCongViec.ChoXuLy;

    public int SoLanThu { get; set; }

    public int SoLanThuToiDa { get; set; } = 3;

    [Range(0, 100)]
    public int TienDo { get; set; }

    public DateTime? LanThuTiepTheo { get; set; }

    public DateTime? ThoiDiemHetHanKhoa { get; set; }

    [MaxLength(100)]
    public string? MaWorker { get; set; }

    [MaxLength(100)]
    public string? MaLoi { get; set; }

    [MaxLength(2000)]
    public string? NoiDungLoi { get; set; }

    public DateTime NgayTao { get; set; }
        = DateTime.UtcNow;

    public DateTime? NgayBatDau { get; set; }

    public DateTime? NgayHoanThanh { get; set; }
}
