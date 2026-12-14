using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeroTrust.Api.Migrations
{
    /// <inheritdoc />
    public partial class DenetimIzi : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "DenetimKayitlari",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ZamanUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Olay = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    KayitId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Kullanici = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: true),
                    Detay = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DenetimKayitlari", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_DenetimKayitlari_ZamanUtc",
                table: "DenetimKayitlari",
                column: "ZamanUtc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "DenetimKayitlari");
        }
    }
}
