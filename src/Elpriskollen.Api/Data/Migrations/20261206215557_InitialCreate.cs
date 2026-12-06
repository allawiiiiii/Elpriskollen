using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Elpriskollen.Api.Data.Migrations
{
    /// <inheritdoc />
    public partial class InitialCreate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Prices",
                columns: table => new
                {
                    Id = table.Column<int>(type: "INTEGER", nullable: false)
                        .Annotation("Sqlite:Autoincrement", true),
                    Area = table.Column<string>(type: "TEXT", maxLength: 3, nullable: false),
                    Date = table.Column<DateOnly>(type: "TEXT", nullable: false),
                    TimeStart = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    TimeEnd = table.Column<DateTimeOffset>(type: "TEXT", nullable: false),
                    SekPerKwh = table.Column<decimal>(type: "TEXT", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Prices", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Prices_Area_Date",
                table: "Prices",
                columns: new[] { "Area", "Date" });

            migrationBuilder.CreateIndex(
                name: "IX_Prices_Area_TimeStart",
                table: "Prices",
                columns: new[] { "Area", "TimeStart" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Prices");
        }
    }
}
