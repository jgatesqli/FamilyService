using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyOrganizer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPetXp : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "LastPlayAtUtc",
                table: "Pet",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "LastSpecialFoodOn",
                table: "Pet",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "PlaysOn",
                table: "Pet",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "PlaysToday",
                table: "Pet",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<int>(
                name: "Xp",
                table: "Pet",
                type: "integer",
                nullable: false,
                defaultValue: 0);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "LastPlayAtUtc",
                table: "Pet");

            migrationBuilder.DropColumn(
                name: "LastSpecialFoodOn",
                table: "Pet");

            migrationBuilder.DropColumn(
                name: "PlaysOn",
                table: "Pet");

            migrationBuilder.DropColumn(
                name: "PlaysToday",
                table: "Pet");

            migrationBuilder.DropColumn(
                name: "Xp",
                table: "Pet");
        }
    }
}
