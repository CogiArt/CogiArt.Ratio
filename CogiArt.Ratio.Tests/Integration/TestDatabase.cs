// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Tests.Integration;

/// <summary>
/// The database of the integration tests (<c>ratio_test</c> only; the guard refuses any other name). The first use creates it when
/// missing and migrates it once per run; a reset empties the owner, session, preference, LLM, McpClient, AppLink, speech and memory tables and the record of actions, so no test ever
/// finds a stored connection to a real app.
/// </summary>
internal static class TestDatabase
{
    private const string ConnectionVariable = "RATIO_TEST_DB";
    private const string LocalDefault =
        "Host=localhost;Port=5434;Database=ratio_test;Username=postgres;Password=admin";
    private const string ResetStatement =
        "TRUNCATE open_items, memory_habits, memory_habit_evidence, memory_habit_switches, memory_guesses, memory_guess_evidence, memory_readings, memory_long_turn_switches, promises, promise_messages, promise_switches, action_runs, conversation_runs, owner_notice, speech_glossary_entry, speech_setting, app_link_source, app_link_shared_section, memory_candidates, memory_items, mcp_client_call, mcp_client_tool, mcp_client_connection, mcp_client_app_refusal, mcp_client_audit_key, " +
        "llm_daily_usage, llm_task_model, llm_model_sync_log, llm_model_setting, llm_provider_setting, owner_preference, sign_in_event, auth_throttle, " +
        "owner_recovery_code, owner_session, owner_account CASCADE";

    private static bool _migrated;

    internal static string ConnectionString =>
        TestDatabaseGuard.Require(Environment.GetEnvironmentVariable(ConnectionVariable) ?? LocalDefault);

    internal static TBuilder Configure<TBuilder>(TBuilder builder) where TBuilder : DbContextOptionsBuilder
    {
        builder.UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention();
        return builder;
    }

    internal static RatioDbContext CreateContext() => new(Configure(new DbContextOptionsBuilder<RatioDbContext>()).Options);

    internal static async Task ResetAsync()
    {
        await using var context = CreateContext();
        if (!_migrated)
        {
            await context.Database.MigrateAsync();
            _migrated = true;
        }

        await context.Database.ExecuteSqlRawAsync(ResetStatement);
    }
}
