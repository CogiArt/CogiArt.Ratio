// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Regista.Tests.Integration;

/// <summary>
/// The database of the integration tests (<c>regista_test</c> only; the guard refuses any other name). The first use creates it when
/// missing and migrates it once per run; a reset empties the owner, session, preference, LLM, McpClient and memory tables, so no test ever
/// finds a stored connection to a real app.
/// </summary>
internal static class TestDatabase
{
    private const string ConnectionVariable = "REGISTA_TEST_DB";
    private const string LocalDefault =
        "Host=localhost;Port=5434;Database=regista_test;Username=postgres;Password=admin";
    private const string ResetStatement =
        "TRUNCATE memory_candidates, memory_items, mcp_client_call, mcp_client_tool, mcp_client_connection, mcp_client_audit_key, " +
        "llm_task_model, llm_model_sync_log, llm_model_setting, llm_provider_setting, owner_preference, sign_in_event, auth_throttle, " +
        "owner_recovery_code, owner_session, owner_account CASCADE";

    private static bool _migrated;

    internal static string ConnectionString =>
        TestDatabaseGuard.Require(Environment.GetEnvironmentVariable(ConnectionVariable) ?? LocalDefault);

    internal static TBuilder Configure<TBuilder>(TBuilder builder) where TBuilder : DbContextOptionsBuilder
    {
        builder.UseNpgsql(ConnectionString).UseSnakeCaseNamingConvention();
        return builder;
    }

    internal static RegistaDbContext CreateContext() => new(Configure(new DbContextOptionsBuilder<RegistaDbContext>()).Options);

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
