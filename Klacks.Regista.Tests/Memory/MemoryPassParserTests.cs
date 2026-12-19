// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;
using Klacks.Regista.Api.Domain.Constants;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// The pass output is strict JSON: one root key <c>entries</c>, each entry only the known keys with the right types, at most three
/// entries, texts and quotes within their caps. Anything else discards the whole output (null), never a part of it. One surrounding
/// code fence is tolerated, nothing else.
/// </summary>
[TestFixture]
public class MemoryPassParserTests
{
    private const string Valid =
        "{\"entries\":[{\"kind\":\"Rule\",\"text\":\"Address customers formally.\",\"quote\":\"Kunden immer per Sie\",\"replacesItemId\":null,\"command\":true,\"pastedMarker\":null}]}";

    [Test]
    public void A_valid_output_gives_its_entries()
    {
        var entries = MemoryPassParser.Parse(Valid).ShouldNotBeNull();

        entries.Count.ShouldBe(1);
        entries[0].ShouldBe(new MemoryPassEntry(MemoryPassKind.Rule, "Address customers formally.", "Kunden immer per Sie", null, true, null));
    }

    [Test]
    public void Optional_keys_may_be_missing_and_one_code_fence_is_tolerated()
    {
        var entries = MemoryPassParser.Parse("```json\n{\"entries\":[{\"kind\":\"Preference\",\"text\":\"Short answers.\",\"quote\":\"kurz\",\"command\":false}]}\n```")
            .ShouldNotBeNull();

        entries.Single().Kind.ShouldBe(MemoryPassKind.Preference);
        MemoryPassParser.Parse("{\"entries\":[]}").ShouldNotBeNull().ShouldBeEmpty();
        MemoryPassParser.Parse("{\"entries\":[{\"kind\":\"Rule\",\"text\":\"\",\"quote\":\"merk dir das\",\"command\":true,\"pastedMarker\":2}]}")
            .ShouldNotBeNull().Single().PastedMarker.ShouldBe(2);
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("done")]
    [TestCase("Sure! {\"entries\":[]}")]
    [TestCase("{\"entries\":[],\"note\":\"x\"}")]
    [TestCase("{\"items\":[]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Rule\",\"text\":\"a\",\"quote\":\"q\",\"command\":\"yes\"}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Habit\",\"text\":\"a\",\"quote\":\"q\",\"command\":false}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Rule\",\"text\":\"a\",\"quote\":\"\",\"command\":false}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Rule\",\"text\":\"\",\"quote\":\"q\",\"command\":false}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Rule\",\"text\":\"a\",\"quote\":\"q\",\"command\":false,\"extra\":1}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Rule\",\"text\":\"a\",\"quote\":\"q\",\"command\":false,\"replacesItemId\":\"not-a-guid\"}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Rule\",\"text\":\"a\",\"quote\":\"q\",\"command\":true,\"pastedMarker\":0}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Rule\",\"text\":\"a\",\"quote\":\"q\",\"command\":true,\"pastedMarker\":1.5}]}")]
    [TestCase("{\"entries\":[{\"kind\":\" Rule\",\"text\":\"a\",\"quote\":\"q\",\"command\":false}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Rule \",\"text\":\"a\",\"quote\":\"q\",\"command\":false}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"rule\",\"text\":\"a\",\"quote\":\"q\",\"command\":false}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"1\",\"text\":\"a\",\"quote\":\"q\",\"command\":false}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"2\",\"text\":\"a\",\"quote\":\"q\",\"command\":false}]}")]
    [TestCase("{\"entries\":[{\"kind\":\" 1\",\"text\":\"a\",\"quote\":\"q\",\"command\":false}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Rule, Preference\",\"text\":\"a\",\"quote\":\"q\",\"command\":false}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Rule\",\"text\":\"a\",\"quote\":\"q\",\"command\":false,\"command\":true}]}")]
    [TestCase("{\"entries\":[{\"kind\":\"Rule\",\"kind\":\"Rule\",\"text\":\"a\",\"quote\":\"q\",\"command\":false}]}")]
    [TestCase("{\"entries\":[],\"entries\":[]}")]
    public void Anything_else_discards_the_whole_output(string? content)
    {
        MemoryPassParser.Parse(content).ShouldBeNull();
    }

    [Test]
    public void Too_many_entries_and_too_long_texts_discard_the_whole_output()
    {
        var entry = "{\"kind\":\"OneOff\",\"text\":\"\",\"quote\":\"q\",\"command\":false}";
        var tooMany = "{\"entries\":[" + string.Join(",", Enumerable.Repeat(entry, MemoryLimits.PassMaxEntries + 1)) + "]}";
        var longText = "{\"entries\":[{\"kind\":\"Rule\",\"text\":\"" + new string('a', MemoryLimits.ItemMaxChars + 1) + "\",\"quote\":\"q\",\"command\":false}]}";
        var longQuote = "{\"entries\":[{\"kind\":\"Rule\",\"text\":\"a\",\"quote\":\"" + new string('q', MemoryLimits.QuoteMaxChars + 1) + "\",\"command\":false}]}";

        MemoryPassParser.Parse(tooMany).ShouldBeNull();
        MemoryPassParser.Parse(longText).ShouldBeNull();
        MemoryPassParser.Parse(longQuote).ShouldBeNull();
    }

    [Test]
    public void The_instructions_name_the_same_entry_cap_as_the_parser()
    {
        MemoryTexts.PassInstructions.ShouldContain($"at most {MemoryLimits.PassMaxEntries} entries");
    }
}
