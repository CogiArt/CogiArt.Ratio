// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Klacks.Regista.Api.Infrastructure.Persistence.Memory;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Regista.Api.Infrastructure.Persistence;

/// <summary>
/// Regista's database context: the library tables of the areas Regista switches on (<see cref="Areas"/>: preferences, LLM, Auth and
/// McpClient; speech, the MCP server and Devices stay off) and Regista's own memory tables (<see cref="MemoryModelConfiguration"/>).
/// </summary>
/// <param name="options">Npgsql with snake_case names (<see cref="RegistaDatabaseSetup"/> and <see cref="RegistaDbContextFactory"/>)</param>
public sealed class RegistaDbContext(DbContextOptions<RegistaDbContext> options) : DbContext(options)
{
    public const KlacksCommonAreas Areas =
        KlacksCommonAreas.Llm | KlacksCommonAreas.Auth | KlacksCommonAreas.McpClient | KlacksCommonAreas.WithoutSpeech;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyKlacksCommonConfigurations(Areas);
        MemoryModelConfiguration.Apply(modelBuilder);
    }
}
