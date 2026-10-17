namespace EventPhotoFinder.ViewModels;

public sealed record PublicServicePlan(string Name, string? Description, int AlbumsPerMonth, int PhotosPerAlbum, int StorageDays, bool FaceSearch,
    decimal? Price=null,int DurationDays=30,long? StorageBytes=null,int? ActiveAlbums=null,int? ScanPhotosPerMonth=null,int? SearchesPerMonth=null,int Id=0);

public sealed class PublicServicePlansViewModel
{
    public IReadOnlyList<PublicServicePlan> Plans { get; init; } = Array.Empty<PublicServicePlan>();
    public bool Unavailable { get; init; }
}
