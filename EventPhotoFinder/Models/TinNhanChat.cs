using System.ComponentModel.DataAnnotations;

namespace EventPhotoFinder.Models;

public sealed class TinNhanChat
{
    public long Id { get; set; }
    public int ThoAnhId { get; set; }
    public NguoiDung ThoAnh { get; set; } = null!;
    public int NguoiGuiId { get; set; }
    public NguoiDung NguoiGui { get; set; } = null!;
    public bool TuQuanTriVien { get; set; }
    [MaxLength(2000)] public string NoiDung { get; set; } = string.Empty;
    public DateTime NgayGui { get; set; } = DateTime.UtcNow;
    public Guid MaYeuCau { get; set; }
    public bool EmailChoGui { get; set; }
    public int EmailSoLanThu { get; set; }
    public DateTime? EmailThuLaiLuc { get; set; }
    public DateTime? EmailDaGuiLuc { get; set; }
}
