using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Promises : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "promise_messages",
                columns: table => new
                {
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    tries = table.Column<int>(type: "integer", nullable: false),
                    last_tried_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    read = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_promise_messages", x => x.run_id);
                    table.ForeignKey(
                        name: "fk_promise_messages_conversation_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "conversation_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "promise_switches",
                columns: table => new
                {
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    since_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    owner_created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    stopped_by_counter_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    counter_since_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_round_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_not_kept = table.Column<int>(type: "integer", nullable: false),
                    last_left = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_promise_switches", x => x.owner_id);
                });

            migrationBuilder.CreateTable(
                name: "promises",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    matter = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    due_on = table.Column<DateOnly>(type: "date", nullable: true),
                    run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    quote_start = table.Column<int>(type: "integer", nullable: true),
                    quote_length = table.Column<int>(type: "integer", nullable: true),
                    said_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    found_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    kept_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    end = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    ended_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_promises", x => x.id);
                    table.CheckConstraint("ck_promises_end_and_time", "(\"end\" IS NULL) = (ended_utc IS NULL)");
                    table.CheckConstraint("ck_promises_no_promise_without_matter", "\"end\" IS DISTINCT FROM 'NoPromise' OR matter IS NULL");
                    table.CheckConstraint("ck_promises_open_has_matter", "\"end\" IS NOT NULL OR matter IS NOT NULL");
                    table.CheckConstraint("ck_promises_open_has_run_or_kept", "\"end\" IS NOT NULL OR run_id IS NOT NULL OR kept_utc IS NOT NULL");
                    table.CheckConstraint("ck_promises_quote_place", "(quote_start IS NULL) = (quote_length IS NULL) AND (run_id IS NOT NULL OR quote_start IS NULL)");
                    table.CheckConstraint("ck_promises_without_matter_is_bare", "matter IS NOT NULL OR (run_id IS NULL AND due_on IS NULL AND quote_start IS NULL)");
                    table.ForeignKey(
                        name: "fk_promises_conversation_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "conversation_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_promises_owner_id_end",
                table: "promises",
                columns: new[] { "owner_id", "end" });

            migrationBuilder.CreateIndex(
                name: "ix_promises_run_id",
                table: "promises",
                column: "run_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "promise_messages");

            migrationBuilder.DropTable(
                name: "promise_switches");

            migrationBuilder.DropTable(
                name: "promises");
        }
    }
}
