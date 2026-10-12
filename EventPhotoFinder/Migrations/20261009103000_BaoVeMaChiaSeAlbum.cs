using EventPhotoFinder.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable
namespace EventPhotoFinder.Migrations;
[DbContext(typeof(UngDungDbContext))]
[Migration("20261009103000_BaoVeMaChiaSeAlbum")]
public sealed partial class BaoVeMaChiaSeAlbum : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder) => migrationBuilder.AddColumn<string>(
        name: "MaChiaSeBaoVe", table: "Album", type: "nvarchar(max)", nullable: true);
    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropColumn(
        name: "MaChiaSeBaoVe", table: "Album");
}

