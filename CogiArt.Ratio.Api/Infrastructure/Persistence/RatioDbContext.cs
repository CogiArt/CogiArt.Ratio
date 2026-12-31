// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Actions;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Conversations;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using CogiArt.Ratio.Api.Infrastructure.Persistence.OpenItems;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Drafts;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Habits;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Promises;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Reading;
using Microsoft.EntityFrameworkCore;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence;

/// <summary>
/// Ratio's database context: the library tables of the areas Ratio switches on (<see cref="Areas"/>: preferences, speech, LLM, Auth,
/// McpClient, the linked side of AppLink and of the shared sign-in; the MCP server, Devices and the AppLink source stay off) and Ratio's own tables: memory (<see cref="MemoryModelConfiguration"/>), conversations, the record of actions, the list "Still open", the weekly reading, the promises, the supposed habits and the steps on Dictor's drafts.
/// </summary>
/// <param name="options">Npgsql with snake_case names (<see cref="RatioDatabaseSetup"/> and <see cref="RatioDbContextFactory"/>)</param>
public sealed class RatioDbContext(DbContextOptions<RatioDbContext> options) : DbContext(options)
{
    public const CogiArtCommonAreas Areas =
        CogiArtCommonAreas.Llm | CogiArtCommonAreas.Auth | CogiArtCommonAreas.McpClient | CogiArtCommonAreas.AppLinkLinked
        | CogiArtCommonAreas.SignInLinked | CogiArtCommonAreas.OwnerNotices | CogiArtCommonAreas.LlmDailyUsage;

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyCogiArtCommonConfigurations(Areas);
        MemoryModelConfiguration.Apply(modelBuilder);
        ConversationModelConfiguration.Apply(modelBuilder);
        ActionRecordModelConfiguration.Apply(modelBuilder);
        OpenItemModelConfiguration.Apply(modelBuilder);
        ReadingModelConfiguration.Apply(modelBuilder);
        PromiseModelConfiguration.Apply(modelBuilder);
        HabitModelConfiguration.Apply(modelBuilder);
        DraftStepModelConfiguration.Apply(modelBuilder);
    }
}
