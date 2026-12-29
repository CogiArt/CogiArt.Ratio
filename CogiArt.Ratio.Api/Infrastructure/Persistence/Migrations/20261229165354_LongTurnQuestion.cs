using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class LongTurnQuestion : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "memory_guesses",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    matter = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    turn = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    found_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    shown_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    declined_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_memory_guesses", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "memory_long_turn_switches",
                columns: table => new
                {
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    long_turns_since_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    owner_created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    released_utc = table.Column<List<DateTime>>(type: "timestamp with time zone[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_memory_long_turn_switches", x => x.owner_id);
                });

            migrationBuilder.CreateTable(
                name: "memory_readings",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    started_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    seconds = table.Column<int>(type: "integer", nullable: false),
                    messages = table.Column<int>(type: "integer", nullable: false),
                    characters = table.Column<int>(type: "integer", nullable: false),
                    left_out_by_limit = table.Column<int>(type: "integer", nullable: false),
                    calls = table.Column<int>(type: "integer", nullable: false),
                    named = table.Column<int>(type: "integer", nullable: false),
                    discarded_invalid = table.Column<int>(type: "integer", nullable: false),
                    over_candidate_limit = table.Column<int>(type: "integer", nullable: false),
                    blocked_subject = table.Column<int>(type: "integer", nullable: false),
                    blocked_unclear = table.Column<int>(type: "integer", nullable: false),
                    blocked_same = table.Column<int>(type: "integer", nullable: false),
                    blocked_against = table.Column<int>(type: "integer", nullable: false),
                    evidence_gone = table.Column<int>(type: "integer", nullable: false),
                    stored = table.Column<int>(type: "integer", nullable: false),
                    input_tokens = table.Column<int>(type: "integer", nullable: false),
                    output_tokens = table.Column<int>(type: "integer", nullable: false),
                    outcome = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_memory_readings", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "memory_guess_evidence",
                columns: table => new
                {
                    guess_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_memory_guess_evidence", x => new { x.guess_id, x.run_id });
                    table.ForeignKey(
                        name: "fk_memory_guess_evidence_conversation_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "conversation_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_memory_guess_evidence_memory_guesses_guess_id",
                        column: x => x.guess_id,
                        principalTable: "memory_guesses",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_memory_guess_evidence_run_id",
                table: "memory_guess_evidence",
                column: "run_id");

            migrationBuilder.CreateIndex(
                name: "ix_memory_guesses_owner_id_state",
                table: "memory_guesses",
                columns: new[] { "owner_id", "state" });

            migrationBuilder.CreateIndex(
                name: "ix_memory_readings_owner_id_started_utc",
                table: "memory_readings",
                columns: new[] { "owner_id", "started_utc" });

            migrationBuilder.Sql(
                """
                CREATE FUNCTION memory_guesses_drop_without_evidence() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    DELETE FROM memory_guesses guess
                    WHERE guess.id = OLD.guess_id AND guess.kind = 'LongTurn' AND guess.state = 'Waiting'
                        AND NOT EXISTS (SELECT 1 FROM memory_guess_evidence evidence WHERE evidence.guess_id = guess.id);
                    RETURN NULL;
                END
                $$;

                CREATE TRIGGER memory_guess_evidence_gone AFTER DELETE ON memory_guess_evidence
                    FOR EACH ROW EXECUTE FUNCTION memory_guesses_drop_without_evidence();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "memory_guess_evidence");

            migrationBuilder.DropTable(
                name: "memory_long_turn_switches");

            migrationBuilder.DropTable(
                name: "memory_readings");

            migrationBuilder.DropTable(
                name: "memory_guesses");

            migrationBuilder.Sql("DROP FUNCTION memory_guesses_drop_without_evidence();");
        }
    }
}
