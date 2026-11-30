using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyOrganizer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddPetHabitats : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Pet_OwnerUserId",
                table: "Pet");

            migrationBuilder.DropColumn(
                name: "PoopsScoopedOn",
                table: "Pet");

            // Today's scoop state only lasted until midnight; poops are stored rows now.
            migrationBuilder.DropColumn(
                name: "PoopsScooped",
                table: "Pet");

            migrationBuilder.AddColumn<int>(
                name: "Status",
                table: "Pet",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<Guid>(
                name: "HabitatId",
                table: "Pet",
                type: "uuid",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<DateTime>(
                name: "RanAwayAtUtc",
                table: "Pet",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "PetHabitat",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    Name = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    SortOrder = table.Column<int>(type: "integer", nullable: false),
                    Capacity = table.Column<int>(type: "integer", nullable: false),
                    Background = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PetHabitat", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PetHabitat_User_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            // Everyone who already has a pet gets a habitat called "Home" (room for 1) and the pet moves in.
            migrationBuilder.Sql("""
                INSERT INTO "PetHabitat" ("Id", "OwnerUserId", "Name", "SortOrder", "Capacity", "Background", "CreatedAtUtc")
                SELECT gen_random_uuid(), o."OwnerUserId", 'Home', 0, 1, 'auto', now()
                FROM (SELECT DISTINCT "OwnerUserId" FROM "Pet") o;
                UPDATE "Pet" p SET "HabitatId" = h."Id" FROM "PetHabitat" h WHERE h."OwnerUserId" = p."OwnerUserId";
                """);

            migrationBuilder.CreateTable(
                name: "PetDecoration",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    OwnerUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    ItemId = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    HabitatId = table.Column<Guid>(type: "uuid", nullable: true),
                    X = table.Column<double>(type: "double precision", nullable: false),
                    Lane = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: false),
                    Flipped = table.Column<bool>(type: "boolean", nullable: false),
                    PurchasedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PetDecoration", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PetDecoration_PetHabitat_HabitatId",
                        column: x => x.HabitatId,
                        principalTable: "PetHabitat",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_PetDecoration_User_OwnerUserId",
                        column: x => x.OwnerUserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "PetPoop",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    HabitatId = table.Column<Guid>(type: "uuid", nullable: false),
                    PetId = table.Column<Guid>(type: "uuid", nullable: false),
                    Date = table.Column<DateOnly>(type: "date", nullable: false),
                    X = table.Column<double>(type: "double precision", nullable: false),
                    AppearedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ScoopedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    ScoopedByUserId = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PetPoop", x => x.Id);
                    table.ForeignKey(
                        name: "FK_PetPoop_PetHabitat_HabitatId",
                        column: x => x.HabitatId,
                        principalTable: "PetHabitat",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_PetPoop_Pet_PetId",
                        column: x => x.PetId,
                        principalTable: "Pet",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Pet_HabitatId",
                table: "Pet",
                column: "HabitatId");

            migrationBuilder.CreateIndex(
                name: "IX_Pet_OwnerUserId",
                table: "Pet",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PetDecoration_HabitatId",
                table: "PetDecoration",
                column: "HabitatId");

            migrationBuilder.CreateIndex(
                name: "IX_PetDecoration_OwnerUserId",
                table: "PetDecoration",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PetHabitat_OwnerUserId",
                table: "PetHabitat",
                column: "OwnerUserId");

            migrationBuilder.CreateIndex(
                name: "IX_PetPoop_HabitatId",
                table: "PetPoop",
                column: "HabitatId");

            migrationBuilder.CreateIndex(
                name: "IX_PetPoop_PetId_Date",
                table: "PetPoop",
                columns: new[] { "PetId", "Date" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_Pet_PetHabitat_HabitatId",
                table: "Pet",
                column: "HabitatId",
                principalTable: "PetHabitat",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_Pet_PetHabitat_HabitatId",
                table: "Pet");

            migrationBuilder.DropTable(
                name: "PetDecoration");

            migrationBuilder.DropTable(
                name: "PetPoop");

            migrationBuilder.DropTable(
                name: "PetHabitat");

            migrationBuilder.DropIndex(
                name: "IX_Pet_HabitatId",
                table: "Pet");

            migrationBuilder.DropIndex(
                name: "IX_Pet_OwnerUserId",
                table: "Pet");

            migrationBuilder.DropColumn(
                name: "HabitatId",
                table: "Pet");

            migrationBuilder.DropColumn(
                name: "RanAwayAtUtc",
                table: "Pet");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Pet");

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

            migrationBuilder.CreateIndex(
                name: "IX_Pet_OwnerUserId",
                table: "Pet",
                column: "OwnerUserId",
                unique: true);
        }
    }
}
