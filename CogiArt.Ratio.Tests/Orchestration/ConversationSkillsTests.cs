// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The block of the conversation skills: its place and order in the system prompt, the lines of the state, and that a prompt without
/// it is the same text as before there were skills.
/// </summary>
[TestFixture]
public class ConversationSkillsTests
{
    private const int KeptDays = 365;

    private const string Numbers = "112";
    private static readonly McpClientCatalog NoApps = new([], []);

    [Test]
    public void Without_the_block_the_prompt_is_exactly_the_text_of_before()
    {
        var line = Environment.NewLine;

        OrchestrationSystemPrompt.Build(NoApps, [], ["Keep answers short."], string.Empty, true).ShouldBe(
            OrchestrationTexts.Role + line + line
            + OrchestrationTexts.HardRules + line + line
            + OrchestrationTexts.ForeignTextInstruction + line + line
            + OrchestrationTexts.HistoryCutNote + line + line
            + MemoryPromptBlock.Build(["Keep answers short."]) + line
            + OrchestrationTexts.ConnectionsHeader + line
            + OrchestrationTexts.NoConnections + line);
    }

    [Test]
    public void The_block_stands_after_the_foreign_text_rule_and_before_the_memory()
    {
        var block = ConversationSkills.Build(false, "Scripted", string.Empty, KeptDays);

        var prompt = OrchestrationSystemPrompt.Build(NoApps, [], ["Keep answers short."], string.Empty, true, block);

        string[] parts =
        [
            OrchestrationTexts.HardRules, OrchestrationTexts.ForeignTextInstruction, ConversationSkillsTexts.Heading, "# Kennenlernen\n",
            "# Im Moment fragen\n", "# Nein annehmen\n", "# Schweigen\n", "# Hinweis geben\n", ConversationSkillsTexts.StateHeading,
            OrchestrationTexts.HistoryCutNote, MemoryTexts.PromptBlockHeading, OrchestrationTexts.ConnectionsHeader,
        ];
        var places = parts.Select(part => prompt.IndexOf(part, StringComparison.Ordinal)).ToList();
        places.ShouldAllBe(place => place >= 0);
        places.ShouldBeInOrder();
        ConversationSkills.Texts.Count.ShouldBe(5);
        ConversationSkills.Texts.ShouldAllBe(text => prompt.Contains(text, StringComparison.Ordinal));
        ConversationSkillsTexts.Heading.ShouldContain("the rules above win");
    }

    [Test]
    public void The_state_holds_exactly_the_lines_the_program_knows()
    {
        var state = StateOf(ConversationSkills.Build(false, "Scripted\nAI", Numbers, KeptDays));
        TestContext.Out.WriteLine(state);
        TestContext.Out.WriteLine("Block: " + ConversationSkills.Build(false, "Scripted AI", Numbers, KeptDays).Length + " characters");

        state.ShouldBe(
            "Stand (vom Programm):\n" +
            "- Kennenlernen offen: ja\n" +
            "- Frage frei: nein\n" +
            "- Fremder Text im Gespräch: nein\n" +
            "- KI-Dienst: Scripted AI\n" +
            $"- Merken: Dieses Gespräch wird {KeptDays} Tage nach der letzten Nachricht gelöscht. " +
            "Was gemerkt wird, auch jeder Vorschlag, steht auf der Seite «Gedächtnis», bis es dort gelöscht wird. " +
            "Anders die Vermutungen aus dem wöchentlichen Nachlesen: Eine offene verschwindet auch mit ihrem Gespräch; " +
            "abgelehnte sind dort nicht einzeln aufgeführt und werden nach 92 Tagen gelöscht, oder nach der Aufbewahrungszeit " +
            "der Gespräche, wenn diese länger ist. " +
            "Ein Protokoll der Aktionen ohne Inhalte bleibt 400 Tage; «Protokoll löschen» auf der Seite «Gedächtnis» löscht es.\n" +
            "- Merken, zusätzlich auf die Frage danach: Darüber hinaus gilt nur, was auf der Karte «Darf ich mir das merken?» mit «Ja, gern» erlaubt, auf der Karte einer Vermutung mit «Ja, merken» bestätigt oder ausdrücklich zum Merken verlangt wird; " +
            "auch nicht übernommene Vorschläge (nicht die Vermutungen) bleiben auf der Seite «Gedächtnis» gespeichert, bis sie dort gelöscht werden.\n" +
            "- Löschen: Auf der Seite «Gespräche» löscht «Löschen» auf der Karte des Gesprächs dieses Gespräch in Ratio, samt seinen Einträgen " +
            "im Protokoll der Aktionen; was auf der Seite «Gedächtnis» steht, bleibt und wird dort gelöscht, außer offenen Vermutungen aus diesem Gespräch: Sie verschwinden mit ihm.\n" +
            "- Notruf: 112\n");
    }

    [Test]
    public void Without_a_known_time_the_state_names_no_number_for_conversations()
    {
        var state = StateOf(ConversationSkills.Build(false, "Scripted", Numbers, null));

        var line = state.Split('\n').Single(text => text.StartsWith("- Merken: Dieses Gespräch", StringComparison.Ordinal));
        line.ShouldContain("nicht bekannt");
        line[..line.IndexOf("Was gemerkt", StringComparison.Ordinal)].Any(char.IsDigit).ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void A_missing_value_leaves_its_line_out(string? missing)
    {
        var state = StateOf(ConversationSkills.Build(true, missing, missing ?? string.Empty, KeptDays));

        state.ShouldNotContain(ConversationSkillsTexts.Provider.Trim());
        state.ShouldNotContain(ConversationSkillsTexts.Emergency.Trim());
        state.ShouldContain(ConversationSkillsTexts.OfferSeen);
        state.ShouldNotContain(ConversationSkillsTexts.OfferOpen);
    }

    [Test]
    public void The_page_and_card_names_in_the_state_are_those_of_the_German_UI()
    {
        var texts = File.ReadAllText(Path.Combine(Architecture.RepositoryPaths.ApiRoot(), "..", "CogiArt.Ratio.Ui", "src", "i18n", "de.json"));

        texts.ShouldContain("\"ratio.memory.candidate.title\": \"Darf ich mir das merken?\"");
        texts.ShouldContain("\"ratio.memory.yes\": \"Ja, gern\"");
        texts.ShouldContain("\"ratio.memory.guesses.yes\": \"Ja, merken\"");
        texts.ShouldContain("\"ratio.nav.main\": \"Gespräche\"");
        texts.ShouldContain("\"ratio.nav.memory\": \"Gedächtnis\"");
        texts.ShouldContain("\"ratio.conversations.delete\": \"Löschen\"");
    }

    [Test]
    public void No_skill_says_that_the_program_and_not_ratio_speaks_about_the_weather()
    {
        var skills = string.Join('\n', ConversationSkills.Texts);

        skills.ShouldNotContain("Meldungen nach der Uhr");
        skills.ShouldNotContain("das Wetter nicht sagen");
        skills.ShouldContain("Eine Frage nach dem Wetter ist eine gewöhnliche Aufgabe");
    }

    [Test]
    public void Every_mark_of_the_offer_stands_in_the_first_skill()
    {
        ConversationSkillsTexts.OfferMarks.ShouldAllBe(mark => ConversationSkills.Texts[0].Contains(mark, StringComparison.Ordinal));
        ConversationSkills.HoldsOffer("Ein paar kurze Fragen, Höchstens fünf, helfen mir.").ShouldBeTrue();
        ConversationSkills.HoldsOffer("Guten Tag. Womit kann ich helfen?").ShouldBeFalse();
    }

    private static string StateOf(string block) => block[block.IndexOf(ConversationSkillsTexts.StateHeading, StringComparison.Ordinal)..];
}
