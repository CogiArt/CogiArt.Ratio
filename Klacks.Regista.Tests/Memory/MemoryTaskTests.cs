// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Common.Api.Llm;
using Klacks.Regista.Api.Domain.Constants;
using Klacks.Regista.Api.Infrastructure.Llm;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// The memory pass is a model task of its own (the owner may give it a model, else it uses the default model), and the memory limits
/// are the numbers of the design (300 characters an item, 6,000 for the block, 90 days to expiry, two offers per conversation).
/// </summary>
[TestFixture]
public class MemoryTaskTests
{
    [Test]
    public void The_memory_pass_is_a_declared_task_that_falls_back_to_the_default_model()
    {
        var task = RegistaLlmTasks.All.Single(declared => declared.Key == RegistaLlmTaskKeys.MemoryPass);

        task.FallbackToDefault.ShouldBeTrue();
        task.LabelKey.ShouldBe("regista.task.memory-pass");
        Regex.IsMatch(task.Key, LlmTaskKeys.KeyPattern).ShouldBeTrue();
    }

    [Test]
    public void The_limits_follow_the_design()
    {
        MemoryLimits.ItemMaxChars.ShouldBe(300);
        MemoryLimits.BlockMaxChars.ShouldBe(6_000);
        MemoryLimits.CandidateExpiryDays.ShouldBe(90);
        MemoryLimits.OffersPerConversation.ShouldBe(2);
        MemoryLimits.PastedVerbatimMaxChars.ShouldBe(MemoryLimits.ItemMaxChars);
    }
}
