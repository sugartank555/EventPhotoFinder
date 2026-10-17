namespace EventPhotoFinder.Models;

public sealed class TrangThaiDocChat
{
    public int NguoiDungId { get; set; }
    public int ThoAnhId { get; set; }
    public long TinNhanCuoiDaDoc { get; set; }
}

public sealed class YeuCauGoiDaXem
{
    public int NguoiDungId { get; set; }
    public int YeuCauDangKyGoiId { get; set; }
}
