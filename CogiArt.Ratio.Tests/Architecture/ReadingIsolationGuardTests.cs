// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The weekly reading's guesses have no effect: only the reading itself, its routes, the memory page's routes and the activation in
/// the store name its types or tables, so no prompt builder, selection, pass or tool can reach them. The switch is set by the owner's
/// route alone.
/// </summary>
[TestFixture]
public class ReadingIsolationGuardTests
{
    private static readonly string[] Tokens =
    [
        "MemoryGuess", "MemoryLongTurnSwitch", "MemoryReading", "IReadingStore", "ReadingStore", "LongTurnReadingRunner", "LongTurnReadingWorker", "GuessReader",
        "GuessView", "LongTurnReadingRunner", "LongTurnReadingWorker", "LongTurnDue", "LongTurnHistory", "LongTurnStateReader", "ReadingTables", "memory_guess", "memory_reading", "memory_long_turn",
    ];

    private static readonly string[] Allowed =
    [
        "Application/Reading/",
        "Domain/Reading/",
        "Domain/Constants/ReadingTables.cs",
        "Infrastructure/Persistence/Reading/",
        "Infrastructure/Persistence/RatioDbContext.cs",
        "Infrastructure/Persistence/Memory/MemoryStore.cs",
        "Presentation/Endpoints/LongTurnEndpoints.cs",
        "Presentation/Endpoints/MemoryEndpoints.cs",
    ];

    private static readonly string[] SwitchFiles =
    [
        "Application/Reading/IReadingStore.cs",
        "Infrastructure/Persistence/Reading/ReadingStore.cs",
        "Presentation/Endpoints/LongTurnEndpoints.cs",
    ];

    [Test]
    public void No_prompt_selection_pass_or_tool_refers_to_guesses_or_readings() =>
        SourceTokenScan.ScanApi(Tokens, Allowed).ShouldBeEmpty();

    [Test]
    public void Only_the_owners_route_sets_the_switch() =>
        SourceTokenScan.ScanApi(["SetLongTurnSwitchAsync"], SwitchFiles).ShouldBeEmpty();

    [Test]
    public void The_scan_finds_a_prompt_that_reads_guesses() =>
        SourceTokenScan.Find("store.GuessesAsync(); IReadingStore store;", "Application/Orchestration/OrchestrationRunLoop.cs", Tokens, Allowed)
            .ShouldContain("IReadingStore");
}
