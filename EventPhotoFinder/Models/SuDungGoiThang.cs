namespace EventPhotoFinder.Models;

public sealed class SuDungGoiThang
{
    public int StudioId { get; set; }
    public DateTime Thang { get; set; }
    public int SoAnhQuet { get; set; }
    public int SoLuotTim { get; set; }
}

public sealed class TepLuuTru
{
    [System.ComponentModel.DataAnnotations.MaxLength(450)] public string DuongDan { get; set; } = "";
    public int StudioId { get; set; }
    public int? AlbumId { get; set; }
    public long SoBytes { get; set; }
    [System.ComponentModel.DataAnnotations.MaxLength(32)] public string? MaGiuCho { get; set; }
    public DateTime? GiuChoDen { get; set; }
}
