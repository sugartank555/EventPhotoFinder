using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventPhotoFinder.Migrations
{
    /// <inheritdoc />
    public partial class ChonThuMucConDrive : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "ThuMucDriveDaChonJson",
                table: "Album",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ThuMucDriveDaChonJson",
                table: "Album");
        }
    }
}
