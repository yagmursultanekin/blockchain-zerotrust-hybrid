using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeroTrust.Api.Migrations
{
    /// <inheritdoc />
    public partial class KritikTalepler : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "KritikTalepler",
                columns: table => new
                {
                    Id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("SqlServer:Identity", "1, 1"),
                    ZincirTalepNo = table.Column<long>(type: "bigint", nullable: false),
                    Tur = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                    Departman = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ParametreHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    EtkilenenKayit = table.Column<int>(type: "int", nullable: false),
                    Olusturan = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                    OlusturmaUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    TalepTx = table.Column<string>(type: "nvarchar(66)", maxLength: 66, nullable: true),
                    Uygulandi = table.Column<bool>(type: "bit", nullable: false),
                    UygulamaUtc = table.Column<DateTime>(type: "datetime2", nullable: true),
                    SilinenKayit = table.Column<int>(type: "int", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_KritikTalepler", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_KritikTalepler_ZincirTalepNo",
                table: "KritikTalepler",
                column: "ZincirTalepNo",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "KritikTalepler");
        }
    }
}
