using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace FamilyOrganizer.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    /// <remarks>
    /// Hand-edited: MovieDownload becomes MediaDownload (movies and music) by renaming the table, so existing
    /// downloads are kept; its single FileName becomes the FileNames list. Radio starts as on wherever live TV is on.
    /// </remarks>
    public partial class AddMusic : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.RenameTable(name: "MovieDownload", newName: "MediaDownload");
            migrationBuilder.Sql("""ALTER TABLE "MediaDownload" RENAME CONSTRAINT "PK_MovieDownload" TO "PK_MediaDownload";""");
            migrationBuilder.RenameIndex(name: "IX_MovieDownload_Identifier", table: "MediaDownload", newName: "IX_MediaDownload_Identifier");
            migrationBuilder.RenameIndex(name: "IX_MovieDownload_Status_CreatedAtUtc", table: "MediaDownload", newName: "IX_MediaDownload_Status_CreatedAtUtc");

            migrationBuilder.AddColumn<int>(
                name: "Kind",
                table: "MediaDownload",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "Artist",
                table: "MediaDownload",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<List<string>>(
                name: "FileNames",
                table: "MediaDownload",
                type: "text[]",
                nullable: false,
                defaultValueSql: "'{}'");

            migrationBuilder.Sql("""UPDATE "MediaDownload" SET "FileNames" = ARRAY["FileName"];""");

            migrationBuilder.DropColumn(
                name: "FileName",
                table: "MediaDownload");

            migrationBuilder.AddColumn<bool>(
                name: "AllowRadio",
                table: "WatchProfile",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.Sql("""UPDATE "WatchProfile" SET "AllowRadio" = "AllowLiveTv";""");

            migrationBuilder.CreateTable(
                name: "RadioStation",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uuid", nullable: false),
                    StationUuid = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    Name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    StreamUrl = table.Column<string>(type: "text", nullable: false),
                    IconUrl = table.Column<string>(type: "text", nullable: true),
                    Tags = table.Column<string>(type: "text", nullable: true),
                    CountryCode = table.Column<string>(type: "text", nullable: true),
                    Codec = table.Column<string>(type: "text", nullable: true),
                    Bitrate = table.Column<int>(type: "integer", nullable: true),
                    AddedByUserId = table.Column<Guid>(type: "uuid", nullable: false),
                    AddedAtUtc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_RadioStation", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_RadioStation_StationUuid",
                table: "RadioStation",
                column: "StationUuid",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "RadioStation");

            migrationBuilder.DropColumn(
                name: "AllowRadio",
                table: "WatchProfile");

            // Music downloads have no place in the old movie-only table.
            migrationBuilder.Sql("""DELETE FROM "MediaDownload" WHERE "Kind" <> 0;""");

            migrationBuilder.AddColumn<string>(
                name: "FileName",
                table: "MediaDownload",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql("""UPDATE "MediaDownload" SET "FileName" = COALESCE("FileNames"[1], '');""");

            migrationBuilder.DropColumn(name: "FileNames", table: "MediaDownload");
            migrationBuilder.DropColumn(name: "Artist", table: "MediaDownload");
            migrationBuilder.DropColumn(name: "Kind", table: "MediaDownload");

            migrationBuilder.RenameIndex(name: "IX_MediaDownload_Status_CreatedAtUtc", table: "MediaDownload", newName: "IX_MovieDownload_Status_CreatedAtUtc");
            migrationBuilder.RenameIndex(name: "IX_MediaDownload_Identifier", table: "MediaDownload", newName: "IX_MovieDownload_Identifier");
            migrationBuilder.Sql("""ALTER TABLE "MediaDownload" RENAME CONSTRAINT "PK_MediaDownload" TO "PK_MovieDownload";""");
            migrationBuilder.RenameTable(name: "MediaDownload", newName: "MovieDownload");
        }
    }
}
