using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyOrganizer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPetPoops : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "PoopsScooped",
                table: "Pet",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PoopsScoopedOn",
                table: "Pet",
                type: "date",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "PoopsScooped",
                table: "Pet");

            migrationBuilder.DropColumn(
                name: "PoopsScoopedOn",
                table: "Pet");
        }
    }
}
