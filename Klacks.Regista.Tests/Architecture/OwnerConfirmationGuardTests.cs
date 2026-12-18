// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Regista.Tests.Architecture;

/// <summary>
/// Hard rule: a waiting tool call of another app runs only after the owner's own click in Regista's UI, never because a model asked
/// for it. In the library that is <c>McpClientRun.ConfirmAsync</c>. Regista's own API code may name it only in the files listed in
/// <see cref="OwnerClickRoutes"/>: the owner route that the confirmation button calls (none exists in S0; S2 adds exactly one file
/// here). A tool catalogue, a prompt or an agent loop that names it fails here, so the confirmation can never be offered to the model as
/// a tool.
/// </summary>
[TestFixture]
public class OwnerConfirmationGuardTests
{
    private static readonly string[] ConfirmTokens = ["ConfirmAsync("];

    private static readonly string[] OwnerClickRoutes = [];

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
    public void The_guard_detects_a_confirmation_outside_the_owner_click_route()
    {
        SourceTokenScan.Find("await run.ConfirmAsync(pendingId, ct);", "Application/Orchestration/AgentLoop.cs", ConfirmTokens, OwnerClickRoutes)
            .ShouldContain("ConfirmAsync(");
    }
}
