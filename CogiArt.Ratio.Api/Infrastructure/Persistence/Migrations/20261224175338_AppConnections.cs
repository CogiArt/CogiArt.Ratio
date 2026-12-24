using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class AppConnections : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "sign_in_at_house",
                table: "owner_account",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "previous_display_suffix",
                table: "mcp_client_connection",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "previous_token_expires_utc",
                table: "mcp_client_connection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "previous_token_protected",
                table: "mcp_client_connection",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "remote_token_id",
                table: "mcp_client_connection",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "setup_base_url",
                table: "mcp_client_connection",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "setup_token_set_utc",
                table: "mcp_client_connection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "token_renewal_failed_utc",
                table: "mcp_client_connection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "token_renewed_utc",
                table: "mcp_client_connection",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "same_server_link_id",
                table: "app_link_source",
                type: "uuid",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "app_sign_in_link_mark",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    revoked_link_id = table.Column<Guid>(type: "uuid", nullable: true),
                    asked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_sign_in_link_mark", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "app_sign_in_session",
                columns: table => new
                {
                    session_id = table.Column<Guid>(type: "uuid", nullable: false),
                    link_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    verifier_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    protected_reference = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    confirmed_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    source_ends_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    asked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_sign_in_session", x => x.session_id);
                    table.ForeignKey(
                        name: "fk_app_sign_in_session_owner_session_session_id",
                        column: x => x.session_id,
                        principalTable: "owner_session",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "app_sign_in_sign_off",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    link_id = table.Column<Guid>(type: "uuid", nullable: false),
                    attempt_id = table.Column<Guid>(type: "uuid", nullable: false),
                    kind = table.Column<string>(type: "character varying(7)", maxLength: 7, nullable: false),
                    protected_reference = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_app_sign_in_sign_off", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "emergency_link",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    value_hash = table.Column<string>(type: "character varying(64)", maxLength: 64, nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    invalidated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    session_id = table.Column<Guid>(type: "uuid", nullable: true),
                    reported_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    seen_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_emergency_link", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "mcp_client_app_refusal",
                columns: table => new
                {
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    app = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    occurred_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_client_app_refusal", x => new { x.owner_id, x.app });
                });

            migrationBuilder.CreateIndex(
                name: "ix_emergency_link_value_hash",
                table: "emergency_link",
                column: "value_hash",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "app_sign_in_link_mark");

            migrationBuilder.DropTable(
                name: "app_sign_in_session");

            migrationBuilder.DropTable(
                name: "app_sign_in_sign_off");

            migrationBuilder.DropTable(
                name: "emergency_link");

            migrationBuilder.DropTable(
                name: "mcp_client_app_refusal");

            migrationBuilder.DropColumn(
                name: "sign_in_at_house",
                table: "owner_account");

            migrationBuilder.DropColumn(
                name: "previous_display_suffix",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "previous_token_expires_utc",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "previous_token_protected",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "remote_token_id",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "setup_base_url",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "setup_token_set_utc",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "token_renewal_failed_utc",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "token_renewed_utc",
                table: "mcp_client_connection");

            migrationBuilder.DropColumn(
                name: "same_server_link_id",
                table: "app_link_source");
        }
    }
}
