using EventPhotoFinder.Models;
namespace EventPhotoFinder.ViewModels;
public sealed class SharedAlbumVM
{
    public HinhAnh? CoverPhoto { get; set; }
    public Album? Album{get;set;}
    public string Token{get;set;}="";
    public bool Locked{get;set;}
    public bool FaceReady{get;set;}
    public bool FaceIndexed{get;set;}
    public bool Filtered{get;set;}
    public string? Error{get;set;}
    public int Total{get;set;}
    public int Completed{get;set;}
    public bool Pending{get;set;}
    public int Page{get;set;}=1;
    public int Pages=>Math.Max(1,(Total+47)/48);
    public List<HinhAnh> Photos{get;set;}=new();
}
