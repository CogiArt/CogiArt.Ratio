using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MemoryOwnerFacts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "about_field",
                table: "memory_items",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_owner_fact",
                table: "memory_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "about_field",
                table: "memory_candidates",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_owner_fact",
                table: "memory_candidates",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "about_field",
                table: "memory_items");

            migrationBuilder.DropColumn(
                name: "is_owner_fact",
                table: "memory_items");

            migrationBuilder.DropColumn(
                name: "about_field",
                table: "memory_candidates");

            migrationBuilder.DropColumn(
                name: "is_owner_fact",
                table: "memory_candidates");
        }
    }
}
