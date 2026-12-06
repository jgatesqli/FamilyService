using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyOrganizer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AddWatch : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "MovieDownload",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    Identifier = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    Title = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    Year = table.Column<int>(type: "integer", nullable: true),
                    FileName = table.Column<string>(type: "text", nullable: false),
                    RelativePath = table.Column<string>(type: "text", nullable: true),
                    SizeBytes = table.Column<long>(type: "bigint", nullable: true),
                    DownloadedBytes = table.Column<long>(type: "bigint", nullable: false),
                    Status = table.Column<int>(type: "integer", nullable: false),
                    Error = table.Column<string>(type: "text", nullable: true),
                    LicenseUrl = table.Column<string>(type: "text", nullable: true),
                    RequestedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    CompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MovieDownload", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "WatchProfile",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    UserId = table.Column<Guid>(type: "uuid", nullable: true),
                    JellyfinUserId = table.Column<string>(type: "text", nullable: false),
                    JellyfinUserName = table.Column<string>(type: "text", nullable: false),
                    PasswordProtected = table.Column<string>(type: "text", nullable: false),
                    AccessTokenProtected = table.Column<string>(type: "text", nullable: true),
                    MaxRatingScore = table.Column<int>(type: "integer", nullable: true),
                    AllowLiveTv = table.Column<bool>(type: "boolean", nullable: false),
                    CreatedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WatchProfile", x => x.Id);
                    table.ForeignKey(
                        name: "FK_WatchProfile_User_UserId",
                        column: x => x.UserId,
                        principalTable: "User",
                        principalColumn: "Id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "WatchServer",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    AdminUserName = table.Column<string>(type: "text", nullable: false),
                    AdminPasswordProtected = table.Column<string>(type: "text", nullable: false),
                    ApiKeyProtected = table.Column<string>(type: "text", nullable: false),
                    SetupCompletedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    ChannelPlaylists = table.Column<List<string>>(type: "text[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_WatchServer", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_MovieDownload_Identifier",
                table: "MovieDownload",
                column: "Identifier");

            migrationBuilder.CreateIndex(
                name: "IX_MovieDownload_Status_CreatedAtUtc",
                table: "MovieDownload",
                columns: new[] { "Status", "CreatedAtUtc" });

            migrationBuilder.CreateIndex(
                name: "IX_WatchProfile_UserId",
                table: "WatchProfile",
                column: "UserId",
                unique: true)
                .Annotation("Npgsql:NullsDistinct", false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "MovieDownload");

            migrationBuilder.DropTable(
                name: "WatchProfile");

            migrationBuilder.DropTable(
                name: "WatchServer");
        }
    }
}
