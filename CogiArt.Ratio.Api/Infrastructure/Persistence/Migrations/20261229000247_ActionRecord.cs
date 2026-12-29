using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class ActionRecord : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "action_runs",
                columns: table => new
                {
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    started_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    started_by = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<int>(type: "integer", nullable: false),
                    stop_reason = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_action_runs", x => x.run_id);
                });

            migrationBuilder.CreateTable(
                name: "action_calls",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    ordinal = table.Column<int>(type: "integer", nullable: false),
                    called_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    connection_id = table.Column<Guid>(type: "uuid", nullable: true),
                    known_app = table.Column<int>(type: "integer", nullable: true),
                    tool = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    reads = table.Column<bool>(type: "boolean", nullable: false),
                    outcome = table.Column<int>(type: "integer", nullable: false),
                    not_run_reason = table.Column<int>(type: "integer", nullable: true),
                    library_outcome = table.Column<string>(type: "character varying(32)", maxLength: 32, nullable: true),
                    history_cut = table.Column<bool>(type: "boolean", nullable: false),
                    withheld = table.Column<bool>(type: "boolean", nullable: false),
                    owner_act = table.Column<int>(type: "integer", nullable: false),
                    confirm_reason = table.Column<int>(type: "integer", nullable: true),
                    pasted_before = table.Column<bool>(type: "boolean", nullable: false),
                    remembered_pasted_before = table.Column<bool>(type: "boolean", nullable: false),
                    results_before = table.Column<bool>(type: "boolean", nullable: false),
                    brought_content = table.Column<bool>(type: "boolean", nullable: false),
                    unknown_arguments = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_action_calls", x => x.id);
                    table.ForeignKey(
                        name: "fk_action_calls_action_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "action_runs",
                        principalColumn: "run_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "action_call_arguments",
                columns: table => new
                {
                    call_id = table.Column<Guid>(type: "uuid", nullable: false),
                    position = table.Column<int>(type: "integer", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    name = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    origin = table.Column<int>(type: "integer", nullable: false),
                    compared = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_action_call_arguments", x => new { x.call_id, x.position });
                    table.ForeignKey(
                        name: "fk_action_call_arguments_action_calls_call_id",
                        column: x => x.call_id,
                        principalTable: "action_calls",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_action_calls_owner_id",
                table: "action_calls",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_action_calls_run_id_ordinal",
                table: "action_calls",
                columns: new[] { "run_id", "ordinal" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_action_runs_owner_id_conversation_id",
                table: "action_runs",
                columns: new[] { "owner_id", "conversation_id" });

            migrationBuilder.CreateIndex(
                name: "ix_action_runs_started_utc",
                table: "action_runs",
                column: "started_utc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "action_call_arguments");

            migrationBuilder.DropTable(
                name: "action_calls");

            migrationBuilder.DropTable(
                name: "action_runs");
        }
    }
}
