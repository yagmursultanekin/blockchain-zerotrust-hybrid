using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeroTrust.Api.Migrations
{
    /// <inheritdoc />
    public partial class OlayDinleyici : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MesruSilinenler",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    KayitId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ZincirTalepNo = table.Column<long>(type: "bigint", nullable: false),
                    SilinmeUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MesruSilinenler", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "ZincirIsaretleri",
                columns: table => new
                {
                    Ad = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    SonIslenenBlok = table.Column<long>(type: "bigint", nullable: false),
                    GuncellemeUtc = table.Column<DateTime>(type: "datetime2", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ZincirIsaretleri", x => x.Ad);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MesruSilinenler_KayitId",
                table: "MesruSilinenler",
                column: "KayitId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MesruSilinenler");

            migrationBuilder.DropTable(
                name: "ZincirIsaretleri");
        }
    }
}
