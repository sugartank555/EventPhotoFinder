using System.ComponentModel.DataAnnotations;

namespace EventPhotoFinder.Models;

public enum TrangThaiYeuCauGoi { ChoTuVan, ChoThanhToan, DaKichHoat, DaHuy, HetHan }
public enum CachApDungGoi { SauGoiHienTai, ThayNgay }

public sealed class YeuCauDangKyGoi
{
    public int Id { get; set; }
    public int StudioId { get; set; }
    public Studio Studio { get; set; } = null!;
    public int GoiDichVuId { get; set; }
    public GoiDichVu GoiDichVu { get; set; } = null!;
    [MaxLength(8000)] public string CauHinhGoi { get; set; } = "";
    public decimal? GiaDeXuat { get; set; }
    public decimal? GiaChot { get; set; }
    public CachApDungGoi CachApDung { get; set; }
    public TrangThaiYeuCauGoi TrangThai { get; set; }
    public DateTime NgayTao { get; set; } = DateTime.UtcNow;
    public DateTime? HanThanhToan { get; set; }
    public DateTime? NgayThanhToan { get; set; }
    public DateTime? NgayKhachXacNhan { get; set; }
    // Subscription being replaced when the upgrade was quoted; deliberately not a navigation.
    public int? GoiThayTheId { get; set; }
    [MaxLength(200)] public string? MaGiaoDich { get; set; }
    public int? DangKyGoiId { get; set; }
    public DangKyGoi? DangKyGoi { get; set; }
    // Optimistic version accompanies every admin action, including repeated quote submissions.
    public int PhienBan { get; set; }
    public ICollection<LichSuYeuCauGoi> LichSu { get; set; } = new List<LichSuYeuCauGoi>();
}

public sealed class LichSuYeuCauGoi
{
    public long Id { get; set; }
    public int YeuCauDangKyGoiId { get; set; }
    public YeuCauDangKyGoi YeuCauDangKyGoi { get; set; } = null!;
    public int NguoiDungId { get; set; }
    public NguoiDung NguoiDung { get; set; } = null!;
    public DateTime NgayTao { get; set; } = DateTime.UtcNow;
    [MaxLength(2000)] public string NoiDung { get; set; } = "";
}
