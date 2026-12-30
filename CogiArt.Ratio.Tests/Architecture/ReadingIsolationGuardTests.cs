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
        "Presentation/Endpoints/LongTurnEndpoints.cs",
        "Presentation/Endpoints/MemoryEndpoints.cs",
    ];

    private const string Activation = "GuessActivation";
    private const string ActivationMethod = " ActivateItemCoreAsync(MemoryActivation";
    private static readonly string[] Namespaces = ["Application.Reading", "Domain.Reading"];

    private static readonly string[] NamespaceUsers =
    [
        "Application/Reading/",
        "Application/Promises/",
        "Domain/Reading/",
        "Infrastructure/Persistence/Reading/",
        "Infrastructure/Persistence/RatioDbContext.cs",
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
    public void No_file_outside_the_list_uses_the_namespaces_of_the_reading() =>
        SourceTokenScan.ScanApi(Namespaces, NamespaceUsers).ShouldBeEmpty();

    [Test]
    public void The_namespace_scan_finds_a_prompt_builder_that_imports_the_reading() =>
        SourceTokenScan.Find(
                "using CogiArt.Ratio.Api.Application.Reading;", "Application/Orchestration/OrchestrationRunLoop.cs", Namespaces, NamespaceUsers)
            .ShouldBe(["Application.Reading"]);

    [Test]
    public void The_store_of_the_memory_takes_a_guess_only_in_the_activation_of_an_item()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), "Infrastructure/Persistence/Memory/MemoryStore.cs"));

        source.ShouldContain(Activation);
        Outside(source, ActivationMethod, Activation).ShouldBe(0);
        SourceTokenScan.ScanApi([Activation], ["Infrastructure/Persistence/Memory/MemoryStore.cs", "Infrastructure/Persistence/Reading/"])
            .ShouldBeEmpty();
    }

    [Test]
    public void The_method_scan_finds_a_use_outside_the_activation()
    {
        const string source = "class Store\n{\n    private async Task ActivateItemCoreAsync(MemoryActivation activation)\n    {\n        GuessActivation.Take();\n    }\n\n"
            + "    public void Select()\n    {\n        GuessActivation.Take();\n    }\n}\n";

        Outside(source, ActivationMethod, Activation).ShouldBe(1);
    }

    /// <summary>How often the token stands outside the method, whose body ends at its closing brace of member depth.</summary>
    private static int Outside(string source, string method, string token)
    {
        var text = source.Replace("\r\n", "\n");
        var start = text.IndexOf(method, StringComparison.Ordinal);
        start.ShouldBeGreaterThan(-1);
        var end = text.IndexOf("\n    }\n", start, StringComparison.Ordinal);
        return Count(text, token) - Count(text[start..end], token);
    }

    private static int Count(string text, string token) => text.Split(token).Length - 1;

    [Test]
    public void Only_the_owners_route_sets_the_switch() =>
        SourceTokenScan.ScanApi(["SetLongTurnSwitchAsync"], SwitchFiles).ShouldBeEmpty();

    [Test]
    public void The_scan_finds_a_prompt_that_reads_guesses() =>
        SourceTokenScan.Find("store.GuessesAsync(); IReadingStore store;", "Application/Orchestration/OrchestrationRunLoop.cs", Tokens, Allowed)
            .ShouldContain("IReadingStore");
}
