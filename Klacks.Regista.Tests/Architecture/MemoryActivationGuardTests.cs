// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace Klacks.Regista.Tests.Architecture;

/// <summary>
/// Guard (b): an item becomes active in exactly two places, the owner's memory route (the owner's click) and the pass (an explicit
/// command in the owner's speech). Only those two callers and the store's definition name the activation; only the store names the
/// active status. Both callers must really call it, and a sample proves the scan finds a third caller.
/// </summary>
[TestFixture]
public class MemoryActivationGuardTests
{
    private const string Activation = "ActivateItemAsync";
    private const string ActiveStatus = "MemoryItemStatus.Active";
    private const string Route = "Presentation/Endpoints/MemoryEndpoints.cs";
    private const string Pass = "Application/Memory/MemoryPass.cs";
    private const string Store = "Infrastructure/Persistence/Memory/MemoryStore.cs";
    private static readonly string[] ActivationFiles = [Route, Pass, "Application/Memory/IMemoryStore.cs", Store];

    [Test]
    public void Only_the_route_and_the_pass_activate_an_item()
    {
        SourceTokenScan.ScanApi([Activation], ActivationFiles).ShouldBeEmpty();
    }

    [Test]
    public void Only_the_store_names_the_active_status()
    {
        SourceTokenScan.ScanApi([ActiveStatus], [Store]).ShouldBeEmpty();
    }

    [Test]
    public void Both_places_really_activate()
    {
        foreach (var file in new[] { Route, Pass })
        {
            File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), file)).ShouldContain(Activation + "(");
        }
    }

    [Test]
    public void The_scan_finds_a_third_caller()
    {
        SourceTokenScan.Find("await memory.ActivateItemAsync(activation, ct);", "Application/Orchestration/OrchestrationRunLoop.cs", [Activation], ActivationFiles)
            .ShouldContain(Activation);
    }
}
