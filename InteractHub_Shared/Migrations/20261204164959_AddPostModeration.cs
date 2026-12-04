using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace InteractHub_Shared.Migrations
{
    /// <inheritdoc />
    public partial class AddPostModeration : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "ModeratedAt",
                table: "Post",
                type: "datetime2",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModeratedByUserId",
                table: "Post",
                type: "nvarchar(450)",
                maxLength: 450,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ModerationAttempts",
                table: "Post",
                type: "int",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<string>(
                name: "ModerationCategory",
                table: "Post",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModerationReason",
                table: "Post",
                type: "nvarchar(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ModerationStatus",
                table: "Post",
                type: "nvarchar(32)",
                maxLength: 32,
                nullable: false,
                defaultValue: "Approved");

            migrationBuilder.CreateIndex(
                name: "IX_Post_ModerationStatus",
                table: "Post",
                column: "ModerationStatus");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Post_ModerationStatus",
                table: "Post");

            migrationBuilder.DropColumn(
                name: "ModeratedAt",
                table: "Post");

            migrationBuilder.DropColumn(
                name: "ModeratedByUserId",
                table: "Post");

            migrationBuilder.DropColumn(
                name: "ModerationAttempts",
                table: "Post");

            migrationBuilder.DropColumn(
                name: "ModerationCategory",
                table: "Post");

            migrationBuilder.DropColumn(
                name: "ModerationReason",
                table: "Post");

            migrationBuilder.DropColumn(
                name: "ModerationStatus",
                table: "Post");
        }
    }
}
