using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace EventPhotoFinder.Migrations
{
    /// <inheritdoc />
    public partial class XacNhanNangCapNgay : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "GoiThayTheId",
                table: "YeuCauDangKyGoi",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "NgayKhachXacNhan",
                table: "YeuCauDangKyGoi",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "GoiThayTheId",
                table: "YeuCauDangKyGoi");

            migrationBuilder.DropColumn(
                name: "NgayKhachXacNhan",
                table: "YeuCauDangKyGoi");
        }
    }
}
