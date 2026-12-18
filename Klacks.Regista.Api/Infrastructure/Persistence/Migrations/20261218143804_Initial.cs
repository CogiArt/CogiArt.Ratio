using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Klacks.Regista.Api.Infrastructure.Persistence.Migrations
{
    /// <inheritdoc />
    public partial class Initial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "auth_throttle",
                columns: table => new
                {
                    key = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    failures = table.Column<int>(type: "integer", nullable: false),
                    window_start_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    locked_until_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    lock_level = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_auth_throttle", x => x.key);
                    table.CheckConstraint("ck_auth_throttle_counts", "failures >= 0 AND lock_level >= 0");
                });

            migrationBuilder.CreateTable(
                name: "llm_model_sync_log",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    provider_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    synced_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    new_models_count = table.Column<int>(type: "integer", nullable: false),
                    failed_models_count = table.Column<int>(type: "integer", nullable: false),
                    deactivated_models_count = table.Column<int>(type: "integer", nullable: false),
                    new_model_names = table.Column<List<string>>(type: "text[]", nullable: false),
                    failed_model_names = table.Column<List<string>>(type: "text[]", nullable: false),
                    deactivated_model_names = table.Column<List<string>>(type: "text[]", nullable: false),
                    model_test_results = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llm_model_sync_log", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "llm_provider_setting",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    provider_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    provider_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    protected_api_key = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    base_url = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    api_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    requires_api_key = table.Column<bool>(type: "boolean", nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    priority = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llm_provider_setting", x => x.id);
                    table.UniqueConstraint("ak_llm_provider_setting_provider_id", x => x.provider_id);
                });

            migrationBuilder.CreateTable(
                name: "mcp_client_audit_key",
                columns: table => new
                {
                    id = table.Column<short>(type: "smallint", nullable: false),
                    protected_key = table.Column<string>(type: "text", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_client_audit_key", x => x.id);
                });

            migrationBuilder.CreateTable(
                name: "mcp_client_connection",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    key = table.Column<string>(type: "character varying(12)", maxLength: 12, nullable: false),
                    name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    base_url = table.Column<string>(type: "character varying(400)", maxLength: 400, nullable: false),
                    token_protected = table.Column<string>(type: "text", nullable: false),
                    display_suffix = table.Column<string>(type: "character varying(4)", maxLength: 4, nullable: false),
                    token_set_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    endpoint_version = table.Column<int>(type: "integer", nullable: false),
                    enabled = table.Column<bool>(type: "boolean", nullable: false),
                    server_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    server_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    accepted_server_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    accepted_server_version = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: true),
                    protocol_version = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    scopes_seen = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    last_checked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    last_status = table.Column<short>(type: "smallint", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_client_connection", x => x.id);
                    table.CheckConstraint("ck_mcp_client_connection_key", "key ~ '^[a-z][a-z0-9]{0,11}$'");
                });

            migrationBuilder.CreateTable(
                name: "owner_account",
                columns: table => new
                {
                    id = table.Column<int>(type: "integer", nullable: false),
                    password_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    password_changed_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    protected_totp_secret = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    totp_last_step = table.Column<long>(type: "bigint", nullable: true),
                    totp_enrolled_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_account", x => x.id);
                    table.CheckConstraint("ck_owner_account_single_row", "id = 1");
                    table.CheckConstraint("ck_owner_account_totp", "(protected_totp_secret IS NULL AND totp_enrolled_utc IS NULL AND totp_last_step IS NULL) OR (protected_totp_secret IS NOT NULL AND totp_enrolled_utc IS NOT NULL)");
                });

            migrationBuilder.CreateTable(
                name: "owner_preference",
                columns: table => new
                {
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    theme = table.Column<string>(type: "character varying(16)", maxLength: 16, nullable: true),
                    ui_language = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: true),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_preference", x => x.owner_id);
                    table.CheckConstraint("ck_owner_preference_theme", "theme IS NULL OR theme IN ('light', 'klacks', 'dark', 'high-contrast', 'blue', 'warm', 'oled', 'dimmed')");
                    table.CheckConstraint("ck_owner_preference_ui_language", "ui_language IS NULL OR ui_language IN ('de', 'en', 'fr', 'it')");
                });

            migrationBuilder.CreateTable(
                name: "sign_in_event",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    occurred_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    kind = table.Column<short>(type: "smallint", nullable: false),
                    outcome = table.Column<short>(type: "smallint", nullable: false),
                    method = table.Column<short>(type: "smallint", nullable: true),
                    ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    device_platform = table.Column<short>(type: "smallint", nullable: false),
                    device_browser = table.Column<short>(type: "smallint", nullable: false),
                    session_id = table.Column<Guid>(type: "uuid", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_sign_in_event", x => x.id);
                    table.CheckConstraint("ck_sign_in_event_device_browser", "device_browser IN (0, 1, 2, 3, 4)");
                    table.CheckConstraint("ck_sign_in_event_device_platform", "device_platform IN (0, 1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("ck_sign_in_event_kind", "kind >= 0");
                    table.CheckConstraint("ck_sign_in_event_method", "method IS NULL OR method >= 0");
                    table.CheckConstraint("ck_sign_in_event_outcome", "outcome >= 0");
                });

            migrationBuilder.CreateTable(
                name: "llm_model_setting",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    model_name = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    api_model_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    provider_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    is_enabled = table.Column<bool>(type: "boolean", nullable: false),
                    is_default = table.Column<bool>(type: "boolean", nullable: false),
                    added_by_sync = table.Column<bool>(type: "boolean", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llm_model_setting", x => x.id);
                    table.ForeignKey(
                        name: "fk_llm_model_setting_llm_provider_setting_provider_id",
                        column: x => x.provider_id,
                        principalTable: "llm_provider_setting",
                        principalColumn: "provider_id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "mcp_client_call",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    occurred_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    kind = table.Column<short>(type: "smallint", nullable: false),
                    connection_id = table.Column<Guid>(type: "uuid", nullable: true),
                    connection_name = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    tool_name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: true),
                    run_id = table.Column<Guid>(type: "uuid", nullable: true),
                    outcome = table.Column<short>(type: "smallint", nullable: false),
                    policy = table.Column<short>(type: "smallint", nullable: true),
                    duration_ms = table.Column<int>(type: "integer", nullable: false),
                    request_bytes = table.Column<int>(type: "integer", nullable: true),
                    response_bytes = table.Column<int>(type: "integer", nullable: true),
                    arguments_hmac = table.Column<string>(type: "character(64)", maxLength: 64, nullable: true),
                    result_hmac = table.Column<string>(type: "character(64)", maxLength: 64, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_client_call", x => x.id);
                    table.ForeignKey(
                        name: "fk_mcp_client_call_mcp_client_connection_connection_id",
                        column: x => x.connection_id,
                        principalTable: "mcp_client_connection",
                        principalColumn: "id",
                        onDelete: ReferentialAction.SetNull);
                });

            migrationBuilder.CreateTable(
                name: "mcp_client_tool",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    connection_id = table.Column<Guid>(type: "uuid", nullable: false),
                    name = table.Column<string>(type: "character varying(128)", maxLength: 128, nullable: false),
                    title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    description = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: false),
                    input_schema = table.Column<string>(type: "jsonb", nullable: false),
                    read_only_hint = table.Column<bool>(type: "boolean", nullable: true),
                    destructive_hint = table.Column<bool>(type: "boolean", nullable: true),
                    idempotent_hint = table.Column<bool>(type: "boolean", nullable: true),
                    open_world_hint = table.Column<bool>(type: "boolean", nullable: true),
                    seen_fingerprint = table.Column<string>(type: "character(64)", maxLength: 64, nullable: false),
                    accepted_fingerprint = table.Column<string>(type: "character(64)", maxLength: 64, nullable: true),
                    accepted_title = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    accepted_description = table.Column<string>(type: "character varying(10000)", maxLength: 10000, nullable: true),
                    accepted_input_schema = table.Column<string>(type: "jsonb", nullable: true),
                    accepted_read_only_hint = table.Column<bool>(type: "boolean", nullable: true),
                    policy = table.Column<short>(type: "smallint", nullable: false),
                    unusable_reason = table.Column<short>(type: "smallint", nullable: true),
                    first_seen_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_seen_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    accepted_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    gone_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mcp_client_tool", x => x.id);
                    table.ForeignKey(
                        name: "fk_mcp_client_tool_mcp_client_connection_connection_id",
                        column: x => x.connection_id,
                        principalTable: "mcp_client_connection",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "owner_recovery_code",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    code_hash = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    used_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_recovery_code", x => x.id);
                    table.ForeignKey(
                        name: "fk_owner_recovery_code_owner_account_owner_id",
                        column: x => x.owner_id,
                        principalTable: "owner_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "owner_session",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    owner_id = table.Column<int>(type: "integer", nullable: false),
                    token_hash = table.Column<string>(type: "character(64)", maxLength: 64, nullable: false),
                    auth_method = table.Column<short>(type: "smallint", nullable: false),
                    created_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    last_seen_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    authenticated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    recovery_restricted = table.Column<bool>(type: "boolean", nullable: false),
                    idle_expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    absolute_expires_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    device_platform = table.Column<short>(type: "smallint", nullable: false),
                    device_browser = table.Column<short>(type: "smallint", nullable: false),
                    created_ip = table.Column<string>(type: "character varying(45)", maxLength: 45, nullable: true),
                    revoked_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_owner_session", x => x.id);
                    table.CheckConstraint("ck_owner_session_auth_method", "auth_method >= 0");
                    table.CheckConstraint("ck_owner_session_device_browser", "device_browser IN (0, 1, 2, 3, 4)");
                    table.CheckConstraint("ck_owner_session_device_platform", "device_platform IN (0, 1, 2, 3, 4, 5, 6)");
                    table.CheckConstraint("ck_owner_session_expiry", "idle_expires_utc > created_utc AND absolute_expires_utc > created_utc");
                    table.CheckConstraint("ck_owner_session_token_hash", "token_hash ~ '^[0-9a-f]{64}$'");
                    table.ForeignKey(
                        name: "fk_owner_session_owner_account_owner_id",
                        column: x => x.owner_id,
                        principalTable: "owner_account",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateTable(
                name: "llm_task_model",
                columns: table => new
                {
                    task_key = table.Column<string>(type: "text", nullable: false),
                    model_setting_id = table.Column<Guid>(type: "uuid", nullable: false),
                    updated_utc = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_llm_task_model", x => x.task_key);
                    table.ForeignKey(
                        name: "fk_llm_task_model_llm_model_setting_model_setting_id",
                        column: x => x.model_setting_id,
                        principalTable: "llm_model_setting",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_setting_is_default",
                table: "llm_model_setting",
                column: "is_default",
                unique: true,
                filter: "\"is_default\" = true");

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_setting_model_id",
                table: "llm_model_setting",
                column: "model_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_setting_provider_id",
                table: "llm_model_setting",
                column: "provider_id");

            migrationBuilder.CreateIndex(
                name: "ix_llm_model_sync_log_synced_utc",
                table: "llm_model_sync_log",
                column: "synced_utc");

            migrationBuilder.CreateIndex(
                name: "ix_llm_provider_setting_provider_id",
                table: "llm_provider_setting",
                column: "provider_id",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_llm_task_model_model_setting_id",
                table: "llm_task_model",
                column: "model_setting_id");

            migrationBuilder.CreateIndex(
                name: "ix_mcp_client_call_connection_id",
                table: "mcp_client_call",
                column: "connection_id");

            migrationBuilder.CreateIndex(
                name: "ix_mcp_client_call_occurred_utc",
                table: "mcp_client_call",
                column: "occurred_utc");

            migrationBuilder.CreateIndex(
                name: "ix_mcp_client_call_owner_id_occurred_utc",
                table: "mcp_client_call",
                columns: new[] { "owner_id", "occurred_utc" });

            migrationBuilder.CreateIndex(
                name: "ux_mcp_client_connection_owner_id_key",
                table: "mcp_client_connection",
                columns: new[] { "owner_id", "key" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_mcp_client_tool_connection_id_name",
                table: "mcp_client_tool",
                columns: new[] { "connection_id", "name" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_owner_recovery_code_owner_id",
                table: "owner_recovery_code",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_owner_session_owner_id",
                table: "owner_session",
                column: "owner_id");

            migrationBuilder.CreateIndex(
                name: "ix_owner_session_token_hash",
                table: "owner_session",
                column: "token_hash",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_sign_in_event_occurred_utc",
                table: "sign_in_event",
                column: "occurred_utc");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "auth_throttle");

            migrationBuilder.DropTable(
                name: "llm_model_sync_log");

            migrationBuilder.DropTable(
                name: "llm_task_model");

            migrationBuilder.DropTable(
                name: "mcp_client_audit_key");

            migrationBuilder.DropTable(
                name: "mcp_client_call");

            migrationBuilder.DropTable(
                name: "mcp_client_tool");

            migrationBuilder.DropTable(
                name: "owner_preference");

            migrationBuilder.DropTable(
                name: "owner_recovery_code");

            migrationBuilder.DropTable(
                name: "owner_session");

            migrationBuilder.DropTable(
                name: "sign_in_event");

            migrationBuilder.DropTable(
                name: "llm_model_setting");

            migrationBuilder.DropTable(
                name: "mcp_client_connection");

            migrationBuilder.DropTable(
                name: "owner_account");

            migrationBuilder.DropTable(
                name: "llm_provider_setting");
        }
    }
}
