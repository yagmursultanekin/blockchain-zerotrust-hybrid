using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeroTrust.Api.Migrations
{
    /// <inheritdoc />
    public partial class CalisanTalepleri : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "Departman",
                table: "KullaniciProfilleri");

            migrationBuilder.DropColumn(
                name: "IstenCikarmaUtc",
                table: "KullaniciProfilleri");

            migrationBuilder.DropColumn(
                name: "Maas",
                table: "KullaniciProfilleri");

            migrationBuilder.RenameColumn(
                name: "IstenCikarildi",
                table: "KullaniciProfilleri",
                newName: "ParolaGuncellendi");

            migrationBuilder.AddColumn<string>(
                name: "Durum",
                table: "KullaniciProfilleri",
                type: "nvarchar(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Aktif");

            migrationBuilder.AddColumn<bool>(
                name: "EpostaGuncellendi",
                table: "KullaniciProfilleri",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "UserId",
                table: "Kayitlar",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "TalepAyrintilari",
                columns: table => new
                {
                    TalepId = table.Column<long>(type: "bigint", nullable: false),
                    HedefUserId = table.Column<string>(type: "nvarchar(450)", maxLength: 450, nullable: true),
                    HedefKayitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Ad = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    Soyad = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    Email = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Departman = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    EskiMaas = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true),
                    YeniMaas = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TalepAyrintilari", x => x.TalepId);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Kayitlar_UserId",
                table: "Kayitlar",
                column: "UserId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "TalepAyrintilari");

            migrationBuilder.DropIndex(
                name: "IX_Kayitlar_UserId",
                table: "Kayitlar");

            migrationBuilder.DropColumn(
                name: "Durum",
                table: "KullaniciProfilleri");

            migrationBuilder.DropColumn(
                name: "EpostaGuncellendi",
                table: "KullaniciProfilleri");

            migrationBuilder.DropColumn(
                name: "UserId",
                table: "Kayitlar");

            migrationBuilder.RenameColumn(
                name: "ParolaGuncellendi",
                table: "KullaniciProfilleri",
                newName: "IstenCikarildi");

            migrationBuilder.AddColumn<string>(
                name: "Departman",
                table: "KullaniciProfilleri",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateTime>(
                name: "IstenCikarmaUtc",
                table: "KullaniciProfilleri",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "Maas",
                table: "KullaniciProfilleri",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);
        }
    }
}
