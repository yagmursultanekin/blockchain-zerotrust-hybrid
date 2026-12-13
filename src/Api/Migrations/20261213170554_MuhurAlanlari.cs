using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ZeroTrust.Api.Migrations
{
    /// <inheritdoc />
    public partial class MuhurAlanlari : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "MuhurTx",
                table: "Kayitlar",
                type: "nvarchar(66)",
                maxLength: 66,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "MuhurZamaniUtc",
                table: "Kayitlar",
                type: "datetime2",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "MuhurTx",
                table: "Kayitlar");

            migrationBuilder.DropColumn(
                name: "MuhurZamaniUtc",
                table: "Kayitlar");
        }
    }
}
