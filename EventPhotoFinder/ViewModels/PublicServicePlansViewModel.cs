namespace EventPhotoFinder.ViewModels;

public sealed record PublicServicePlan(string Name, string? Description, int AlbumsPerMonth, int PhotosPerAlbum, int StorageDays, bool FaceSearch);

public sealed class PublicServicePlansViewModel
{
    public IReadOnlyList<PublicServicePlan> Plans { get; init; } = Array.Empty<PublicServicePlan>();
    public bool Unavailable { get; init; }
}
