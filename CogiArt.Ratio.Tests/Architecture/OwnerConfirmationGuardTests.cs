// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// Hard rule: a waiting tool call of another app runs only after the owner's own click in Ratio's UI, never because a model asked
/// for it. In the library that is <c>McpClientRun.ConfirmAsync</c> (and its counterpart <c>DeclineAsync</c>). Ratio's own API code may
/// name them (also as a method group) only in the one file listed in <see cref="OwnerClickRoutes"/>: the owner route that the
/// confirmation buttons call (it confirms inside the request; only the continuation of the run goes to the background). The decision
/// lease that hands out the library's run handle (<c>BeginDecisionAsync</c>) and the hand-over of the library's result
/// (<c>ContinueDecision</c>) are likewise used only there and in the orchestration service that defines them. A tool catalogue, a prompt
/// or an agent loop that names them fails here, so the confirmation can never be offered to the model as a tool.
/// </summary>
[TestFixture]
public class OwnerConfirmationGuardTests
{
    private static readonly string[] ConfirmTokens = ["ConfirmAsync", "DeclineAsync"];

    private static readonly string[] DecisionTokens = ["BeginDecisionAsync", "ContinueDecision", "EndDecision"];

    private static readonly string[] DecisionFiles =
        ["Presentation/Endpoints/OwnerConfirmationEndpoint.cs", "Application/Orchestration/OrchestrationService.cs"];

    private static readonly string[] OwnerClickRoutes = ["Presentation/Endpoints/OwnerConfirmationEndpoint.cs"];

    [Test]
    public void Only_the_owner_click_route_confirms_a_waiting_tool_call()
    {
        RepositoryPaths.OwnApiSourceFiles()
            .SelectMany(path => SourceTokenScan.Find(File.ReadAllText(path), RepositoryPaths.Relative(path), ConfirmTokens, OwnerClickRoutes)
                .Select(token => $"{RepositoryPaths.Relative(path)}: {token}"))
            .ShouldBeEmpty();
    }

    [Test]
    public void The_listed_owner_click_routes_exist()
    {
        foreach (var file in OwnerClickRoutes)
        {
            File.Exists(Path.Combine(RepositoryPaths.ApiRoot(), file)).ShouldBeTrue(file);
        }
    }

    [Test]
    public void Only_the_owner_click_route_starts_and_completes_a_decision()
    {
        RepositoryPaths.OwnApiSourceFiles()
            .SelectMany(path => SourceTokenScan.Find(File.ReadAllText(path), RepositoryPaths.Relative(path), DecisionTokens, DecisionFiles)
                .Select(token => $"{RepositoryPaths.Relative(path)}: {token}"))
            .ShouldBeEmpty();
    }

    [Test]
    public void The_owner_click_route_really_confirms_and_declines()
    {
        var source = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), OwnerClickRoutes[0]));
        ConfirmTokens.ShouldAllBe(token => source.Contains(token, StringComparison.Ordinal));
    }

    [Test]
    public void The_guard_detects_a_confirmation_outside_the_owner_click_route()
    {
        SourceTokenScan.Find("await run.ConfirmAsync(pendingId, ct);", "Application/Orchestration/AgentLoop.cs", ConfirmTokens, OwnerClickRoutes)
            .ShouldContain("ConfirmAsync");
        SourceTokenScan.Find("await run.DeclineAsync(pendingId, ct);", "Application/Orchestration/OrchestrationService.cs", ConfirmTokens, OwnerClickRoutes)
            .ShouldContain("DeclineAsync");
        SourceTokenScan.Find("Func<Guid, CancellationToken, Task> go = run.ConfirmAsync;", "Application/Orchestration/Tools.cs", ConfirmTokens, OwnerClickRoutes)
            .ShouldContain("ConfirmAsync");
    }
}
