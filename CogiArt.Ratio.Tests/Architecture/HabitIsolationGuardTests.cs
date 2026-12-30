// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The supposed habits have no effect: only the reading for habits, its routes, the memory page's routes and the activation in the store
/// name its types or tables, so no prompt builder, selection, search, pass or tool can reach them. The switch is set by the owner's route
/// alone.
/// </summary>
[TestFixture]
public class HabitIsolationGuardTests
{
    private const string MemoryStore = "Infrastructure/Persistence/Memory/MemoryStore.cs";
    private const string Activation = "HabitActivation.";
    private const string ActivationMethod = " ActivateItemCoreAsync(MemoryActivation";
    private const string MethodEnd = "\n    }\n";

    private static readonly string[] Tokens =
    [
        "Application.Habits", "Domain.Habits", "IHabitStore", "HabitStore", "HabitRunner", "HabitWorker", "HabitStateReader", "HabitTables",
        "Set<MemoryHabit", "memory_habit",
    ];

    private static readonly string[] Allowed =
    [
        "Application/Habits/",
        "Domain/Habits/",
        "Domain/Constants/HabitTables.cs",
        "Infrastructure/Persistence/Habits/",
        "Infrastructure/Persistence/Migrations/",
        "Infrastructure/Persistence/RatioDbContext.cs",
        "Presentation/Endpoints/HabitEndpoints.cs",
        "Presentation/Endpoints/HabitNoInput.cs",
        "Presentation/Endpoints/MemoryEndpoints.cs",
    ];

    private static readonly string[] SwitchFiles =
    [
        "Application/Habits/IHabitStore.cs",
        "Infrastructure/Persistence/Habits/HabitStore.cs",
        "Presentation/Endpoints/HabitEndpoints.cs",
    ];

    [Test]
    public void No_prompt_selection_search_pass_or_tool_refers_to_the_habits() =>
        SourceTokenScan.ScanApi(Tokens, Allowed).ShouldBeEmpty();

    [Test]
    public void The_scan_finds_a_prompt_builder_that_imports_the_habits() =>
        SourceTokenScan.Find(
                "using CogiArt.Ratio.Api.Application.Habits;", "Application/Orchestration/OrchestrationRunLoop.cs", Tokens, Allowed)
            .ShouldBe(["Application.Habits"]);

    [Test]
    public void Only_the_owners_route_sets_the_switch() =>
        SourceTokenScan.ScanApi(["SetHabitSwitchAsync"], SwitchFiles).ShouldBeEmpty();

    [Test]
    public void The_store_of_the_memory_takes_a_habit_only_in_the_activation_of_an_item()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), MemoryStore)).Replace("\r\n", "\n");
        var start = source.IndexOf(ActivationMethod, StringComparison.Ordinal);
        start.ShouldBeGreaterThan(-1);
        var method = source[start..source.IndexOf(MethodEnd, start, StringComparison.Ordinal)];

        method.Split(Activation).Length.ShouldBe(2);
        source.Split(Activation).Length.ShouldBe(2);
        SourceTokenScan.ScanApi([Activation], [MemoryStore]).ShouldBeEmpty();
    }
}
