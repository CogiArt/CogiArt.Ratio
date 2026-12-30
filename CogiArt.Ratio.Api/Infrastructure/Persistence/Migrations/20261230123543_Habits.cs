using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Habits : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "memory_habit_switches",
                columns: table => new
                {
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    since_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    owner_created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    stopped_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_round_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_completed_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_messages = table.Column<int>(type: "integer", nullable: false),
                    last_left_out = table.Column<int>(type: "integer", nullable: false),
                    last_named = table.Column<int>(type: "integer", nullable: false),
                    last_not_kept = table.Column<int>(type: "integer", nullable: false),
                    wrong_answers = table.Column<List<bool>>(type: "boolean[]", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_memory_habit_switches", x => x.owner_id);
                });

            migrationBuilder.CreateTable(
                name: "memory_habits",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    sentence = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: false),
                    shown_sentence = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    kind = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    keywords = table.Column<List<string>>(type: "text[]", nullable: false),
                    state = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    found_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    missed = table.Column<int>(type: "integer", nullable: false),
                    shown_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    declined_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_memory_habits", x => x.id);
                    table.CheckConstraint("ck_memory_habits_declined_is_bare", "state <> 'Declined' OR (shown_sentence IS NULL AND kind IS NULL AND cardinality(keywords) = 0 AND declined_utc IS NOT NULL)");
                    table.CheckConstraint("ck_memory_habits_shown_has_sentence", "state <> 'Waiting' OR (shown_utc IS NULL) = (shown_sentence IS NULL)");
                });

            migrationBuilder.CreateTable(
                name: "memory_habit_evidence",
                columns: table => new
                {
                    habit_id = table.Column<Guid>(type: "uuid", nullable: false),
                    run_id = table.Column<Guid>(type: "uuid", nullable: false),
                    conversation_id = table.Column<Guid>(type: "uuid", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_memory_habit_evidence", x => new { x.habit_id, x.run_id });
                    table.ForeignKey(
                        name: "fk_memory_habit_evidence_conversation_runs_run_id",
                        column: x => x.run_id,
                        principalTable: "conversation_runs",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "fk_memory_habit_evidence_memory_habits_habit_id",
                        column: x => x.habit_id,
                        principalTable: "memory_habits",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_memory_habit_evidence_run_id",
                table: "memory_habit_evidence",
                column: "run_id");

            migrationBuilder.CreateIndex(
                name: "ix_memory_habits_owner_id_state",
                table: "memory_habits",
                columns: new[] { "owner_id", "state" });

            migrationBuilder.Sql(
                """
                CREATE FUNCTION memory_habits_drop_without_evidence() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                    DELETE FROM memory_habits habit
                    WHERE habit.id = OLD.habit_id AND habit.state = 'Waiting'
                        AND (SELECT count(*) FROM memory_habit_evidence evidence WHERE evidence.habit_id = habit.id) < 2;
                    RETURN NULL;
                END
                $$;

                CREATE TRIGGER memory_habit_evidence_gone AFTER DELETE ON memory_habit_evidence
                    FOR EACH ROW EXECUTE FUNCTION memory_habits_drop_without_evidence();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "memory_habit_evidence");

            migrationBuilder.DropTable(
                name: "memory_habit_switches");

            migrationBuilder.DropTable(
                name: "memory_habits");

            migrationBuilder.Sql("DROP FUNCTION memory_habits_drop_without_evidence();");
        }
    }
}
