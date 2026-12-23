// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// When a waiting call is told in plain words: only Dictor's two writing tools with exactly the known arguments in the known shapes
/// (anything else: no plain view, the card shows everything as it is), and every text shown that way reveals invisible characters.
/// </summary>
[TestFixture]
public class ConfirmationPlainTests
{
    private const string OrderId = "3f2504e0-4f89-41d3-9a0c-0305e82c3301";

    [TestCase("""{"instruction":"Dear team"}""", ConfirmationTemplate.DictorDraft, null)]
    [TestCase("""{"instruction":"Dear team","verbatim":false,"template":"offer"}""", ConfirmationTemplate.DictorDraft, "offer")]
    [TestCase("""{"instruction":"Dear team","verbatim":true,"template":"letter"}""", ConfirmationTemplate.DictorSaveDraft, "letter")]
    public void A_new_draft_is_told_in_plain_words(string json, ConfirmationTemplate template, string? form) =>
        Plain("create_draft", json).ShouldBe(new ConfirmationPlain(template, "Dear team", form, null));

    [Test]
    public void A_revision_names_the_order_it_replaces_the_draft_of() =>
        Plain("revise_draft", $$"""{"orderId":"{{OrderId}}","instruction":"Shorter"}""")
            .ShouldBe(new ConfirmationPlain(ConfirmationTemplate.DictorReviseDraft, "Shorter", null, OrderId));

    [TestCase("create_draft", "{}")]
    [TestCase("create_draft", """{"instruction":"  "}""")]
    [TestCase("create_draft", """{"instruction":5}""")]
    [TestCase("create_draft", """{"instruction":["a"]}""")]
    [TestCase("create_draft", """{"Instruction":"a"}""")]
    [TestCase("create_draft", """{"instruction":"a","text":"b"}""")]
    [TestCase("create_draft", """{"instruction":"a","recipient":"x@y.z"}""")]
    [TestCase("create_draft", """{"instruction":"a","verbatim":"true"}""")]
    [TestCase("create_draft", """{"instruction":"a","verbatim":null}""")]
    [TestCase("create_draft", """{"instruction":"a","verbatim":true}""")]
    [TestCase("create_draft", """{"instruction":"a","verbatim":true,"template":"sheet"}""")]
    [TestCase("create_draft", """{"instruction":"a","template":"mail"}""")]
    [TestCase("create_draft", """{"instruction":"a","template":{"name":"letter"}}""")]
    [TestCase("revise_draft", """{"instruction":"a"}""")]
    [TestCase("revise_draft", """{"orderId":"the last one","instruction":"a"}""")]
    [TestCase("revise_draft", """{"orderId":"3f2504e0-4f89-41d3-9a0c-0305e82c3301","instruction":"a","verbatim":true}""")]
    [TestCase("revise_draft", """{"orderId":" 3f2504e0-4f89-41d3-9a0c-0305e82c3301","instruction":"a"}""")]
    [TestCase("revise_draft", """{"orderId":"3f2504e0-4f89-41d3-9a0c-0305e82c3301\u2028\u00a0","instruction":"a"}""")]
    [TestCase("get_draft", """{"instruction":"a"}""")]
    public void Anything_else_gets_no_plain_view(string tool, string json) => Plain(tool, json).ShouldBeNull();

    [Test]
    public void The_same_tool_name_of_another_app_gets_no_plain_view() =>
        ConfirmationPlains.Of(false, "create_draft", Arguments("""{"instruction":"a"}""")).ShouldBeNull();

    [TestCase("a\u202eb", "a\\u202eb")]
    [TestCase("a\u200bb", "a\\u200bb")]
    [TestCase("a\u2028b", "a\\u2028b")]
    [TestCase("a\u0007b", "a\\u0007b")]
    [TestCase("a\rb", "a\\u000db")]
    [TestCase("a\u3164b", "a\\u3164b")]
    [TestCase("a\ufe01b", "a\\ufe01b")]
    [TestCase("a\U000E0041b", "a\\udb40\\udc41b")]
    [TestCase("a\U000E0100b", "a\\udb40\\udd00b")]
    [TestCase("line\r\nnext\ttab", "line\nnext\ttab")]
    [TestCase("Bonjour\u202f! \u00e9 \U0001F600 \u2764\ufe0f", "Bonjour\u202f! \u00e9 \U0001F600 \u2764\ufe0f")]
    public void Invisible_characters_are_revealed(string text, string shown) => InvisibleText.Reveal(text).ShouldBe(shown);

    [Test]
    public void Half_a_surrogate_pair_is_revealed() =>
        InvisibleText.Reveal("a" + (char)0xD800 + "b").ShouldBe("a\\ud800b");

    private static ConfirmationPlain? Plain(string tool, string json) => ConfirmationPlains.Of(true, tool, Arguments(json));

    private static JsonObject Arguments(string json) => (JsonObject)JsonNode.Parse(json)!;
}
