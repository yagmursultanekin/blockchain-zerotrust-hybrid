using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeroTrust.Api.Migrations
{
    /// <inheritdoc />
    public partial class KullaniciDepartmanBildirim : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "Departman",
                table: "KullaniciProfilleri",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<bool>(
                name: "IstenCikarildi",
                table: "KullaniciProfilleri",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "IstenCikarmaUtc",
                table: "KullaniciProfilleri",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "Bildirimler",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Veri = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                    OlusturmaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Okundu = table.Column<bool>(type: "bit", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Bildirimler", x => x.Id);
                    table.ForeignKey(
                        name: "FK_Bildirimler_AspNetUsers_UserId",
                        column: x => x.UserId,
                        principalTable: "AspNetUsers",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Bildirimler_UserId_Okundu_OlusturmaUtc",
                table: "Bildirimler",
                columns: new[] { "UserId", "Okundu", "OlusturmaUtc" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Bildirimler");

            migrationBuilder.DropColumn(
                name: "Departman",
                table: "KullaniciProfilleri");

            migrationBuilder.DropColumn(
                name: "IstenCikarildi",
                table: "KullaniciProfilleri");

            migrationBuilder.DropColumn(
                name: "IstenCikarmaUtc",
                table: "KullaniciProfilleri");
        }
    }
}
