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
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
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
