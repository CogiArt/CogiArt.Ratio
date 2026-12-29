// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory;

/// <summary>
/// Pins the two sentences of the pass instructions about topics an entry leaves alone. They are instructions to a model; these tests
/// hold their wording only and say nothing about what a model does with them.
/// </summary>
[TestFixture]
public class MemoryTopicInstructionTests
{
    [Test]
    public void The_pass_is_told_to_give_no_entry_on_these_topics_except_by_command()
    {
        MemoryTexts.PassInstructions.ShouldContain(
            "Never give an entry that tells something about anybody's health, faith, politics, love life, origin or money troubles, even when it " +
            "is said in passing or fits a kind; only with command = true may such a sentence be an entry.");
    }

    [Test]
    public void The_pass_is_told_to_give_no_fact_about_the_owner_on_these_topics()
    {
        MemoryTexts.PassInstructions.ShouldContain(
            "Never give a postal code, a street or a phone number, and never a fact about health, faith, politics, love life, origin or money troubles.");
    }
}
