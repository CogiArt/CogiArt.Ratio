// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The lines of the promises have no effect: only the reading for promises, its routes and the daily housekeeping name its types or
/// tables, so no prompt builder, selection, search, pass or tool can reach them. The run routes name them only to check that a line the
/// owner asks help with is open and to count that; no text of a line goes from there to the model. The switches are set by the owner's
/// route alone.
/// </summary>
[TestFixture]
public class PromiseIsolationGuardTests
{
    private static readonly string[] Tokens =
    [
        "Application.Promises", "Domain.Promises", "IPromiseStore", "PromiseStore", "PromiseRunner", "PromiseWorker", "PromiseStateReader",
        "PromiseTables", "Set<Promise", "promise_messages", "promise_switches",
    ];

    private static readonly string[] Allowed =
    [
        "Application/Promises/",
        "Domain/Promises/",
        "Domain/Constants/PromiseTables.cs",
        "Infrastructure/Persistence/Promises/",
        "Infrastructure/Persistence/Migrations/",
        "Infrastructure/Persistence/RatioDbContext.cs",
        "Presentation/Endpoints/PromiseEndpoints.cs",
        "Presentation/Endpoints/RunEndpoints.cs",
        "Application/Orchestration/ConversationKeeper.cs",
    ];

    private static readonly string[] SwitchFiles =
    [
        "Application/Promises/IPromiseStore.cs",
        "Infrastructure/Persistence/Promises/PromiseStore.cs",
        "Presentation/Endpoints/PromiseEndpoints.cs",
    ];

    [Test]
    public void No_prompt_selection_search_pass_or_tool_refers_to_the_promises() =>
        SourceTokenScan.ScanApi(Tokens, Allowed).ShouldBeEmpty();

    [Test]
    public void The_scan_finds_a_prompt_builder_that_imports_the_promises() =>
        SourceTokenScan.Find(
                "using CogiArt.Ratio.Api.Application.Promises;", "Application/Orchestration/OrchestrationRunLoop.cs", Tokens, Allowed)
            .ShouldBe(["Application.Promises"]);

    [Test]
    public void Only_the_owners_route_sets_the_switch_and_decides() =>
        SourceTokenScan.ScanApi(["SetSwitchAsync", "SetOfferSwitchAsync", "DeclineOfferAsync", "PromiseDecision."], SwitchFiles).ShouldBeEmpty();
}
