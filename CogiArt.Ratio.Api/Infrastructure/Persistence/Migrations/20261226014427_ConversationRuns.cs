using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ConversationRuns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "conversation_runs",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sequence = table.Column<long>(type: "bigint", nullable: false),
                    last_message_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    closed = table.Column<bool>(type: "boolean", nullable: false),
                    data = table.Column<string>(type: "jsonb", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conversation_runs", x => x.id);
                });

            migrationBuilder.CreateIndex(
                name: "ix_conversation_runs_owner_id_conversation_id",
                table: "conversation_runs",
                columns: new[] { "owner_id", "conversation_id" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "conversation_runs");
        }
    }
}
