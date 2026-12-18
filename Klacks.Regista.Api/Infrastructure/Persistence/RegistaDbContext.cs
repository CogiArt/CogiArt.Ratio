// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Common.Api.Core;
using Microsoft.EntityFrameworkCore;

namespace Klacks.Regista.Api.Infrastructure.Persistence;

/// <summary>
/// Regista's database context. In S0 it holds no table of its own: it takes the library tables of the areas Regista switches on
/// (<see cref="Areas"/>: preferences, LLM, Auth and McpClient; speech, the MCP server and Devices stay off).
/// </summary>
/// <param name="options">Npgsql with snake_case names (<see cref="RegistaDatabaseSetup"/> and <see cref="RegistaDbContextFactory"/>)</param>
public sealed class RegistaDbContext(DbContextOptions<RegistaDbContext> options) : DbContext(options)
{
    public const KlacksCommonAreas Areas =
        KlacksCommonAreas.Llm | KlacksCommonAreas.Auth | KlacksCommonAreas.McpClient | KlacksCommonAreas.WithoutSpeech;

    protected override void OnModelCreating(ModelBuilder modelBuilder) => modelBuilder.ApplyKlacksCommonConfigurations(Areas);
}
