using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using System.ComponentModel.DataAnnotations;
using EventPhotoFinder.Models;
namespace EventPhotoFinder.Areas.Photographer.ViewModels;
public sealed class TimKhuonMatVM
{
    [BindNever, ValidateNever] public Album Album { get; set; }=null!;
    public bool ModelSanSang {get;set;}
    public int AnhDaQuet {get;set;}
    public int TongAnh {get;set;}
    public int TongKhuonMat {get;set;}
    [Range(0.36,0.8,ErrorMessage="Ngưỡng tương đồng phải từ 0.36 đến 0.80.")]
    public float Nguong {get;set;}=0.45f;
    public bool DongY {get;set;}
    public bool DaTim {get;set;}
    [BindNever] public string? MaKetQua {get;set;}
    [BindNever] public int TongKetQua {get;set;}
    [BindNever] public int TrangKetQua {get;set;}=1;
    public int SoTrangKetQua => Math.Max(1,(TongKetQua+47)/48);
    [BindNever] public int KhuonMatDaSoSanh {get;set;}
    [BindNever] public float? DiemGanNhat {get;set;}
    [BindNever, ValidateNever] public List<AnhKhopVM> KetQua {get;set;}=new();
    [BindNever, ValidateNever] public List<HinhAnh> AnhTrongAlbum {get;set;}=new();
}
public sealed record AnhKhopVM(HinhAnh Anh,float Diem);

