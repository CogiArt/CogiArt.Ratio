using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class MemoryCandidateHeard : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "heard",
                table: "memory_candidates",
                type: "boolean",
                nullable: false,
                defaultValue: false);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "heard",
                table: "memory_candidates");
        }
    }
}
