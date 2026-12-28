// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// Ratio's own code calls a tool of another app only from the run loop, where the click rule for Visus stands before the call.
/// </summary>
[TestFixture]
public class ToolCallPathGuardTests
{
    [Test]
    public void Only_the_run_loop_calls_a_tool() =>
        SourceTokenScan.ScanApi(["CallToolAsync"], ["../common/", "Application/Orchestration/OrchestrationRunLoop.cs"]).ShouldBeEmpty();
}
