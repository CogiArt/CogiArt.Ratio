// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Ratio.Api.Application.AboutMe;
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
        var block = ConversationSkills.Build(false, "Scripted", string.Empty, KeptDays, true, true);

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
        var state = StateOf(ConversationSkills.Build(false, "Scripted\nAI", Numbers, KeptDays, true, true));
        TestContext.Out.WriteLine(state);
        TestContext.Out.WriteLine("Block: " + ConversationSkills.Build(false, "Scripted AI", Numbers, KeptDays, true, true).Length + " characters");

        state.ShouldBe(
            "Stand (vom Programm):\n" +
            "- Kennenlernen offen: ja\n" +
            "- Frage frei: nein\n" +
            "- Fremder Text im Gespräch: nein\n" +
            "- KI-Dienst: Scripted AI\n" +
            "- Knopf zu «Über mich»: ja\n" +
            $"- Merken: Dieses Gespräch wird {KeptDays} Tage nach der letzten Nachricht gelöscht. " +
            "Was gemerkt wird, auch jeder Vorschlag, steht auf der Seite «Gedächtnis», bis es dort gelöscht wird. " +
            "Anders die Vermutungen aus der wöchentlichen Lesung: Eine offene verschwindet auch mit ihrem Gespräch; " +
            "abgelehnte sind dort nicht einzeln aufgeführt und werden nach 92 Tagen gelöscht, oder nach der Aufbewahrungszeit " +
            "der Gespräche, wenn diese länger ist. " +
            "Eine offene vermutete Gewohnheit verschwindet, sobald weniger als zwei ihrer Nachrichten übrig sind; für abgelehnte gilt " +
            "dasselbe wie für abgelehnte Vermutungen, nach «Zu privat» wird sie sofort gelöscht. " +
            "Ein Protokoll der Aktionen ohne Inhalte bleibt 400 Tage; «Protokoll löschen» auf der Seite «Gedächtnis» löscht es. Was auf der Karte «Über mich» gespeichert ist, bleibt, bis es dort gelöscht wird.\n" +
            "- Merken, zusätzlich auf die Frage danach: Darüber hinaus gilt nur, was auf der Karte «Darf ich mir das merken?» mit «Ja, gern» erlaubt, auf der Karte einer Vermutung mit «Ja, merken» bestätigt oder ausdrücklich zum Merken verlangt wird (nach Gehörtem erst mit dem Klick auf der Karte); " +
            "auch nicht übernommene Vorschläge (nicht die Vermutungen) bleiben auf der Seite «Gedächtnis» gespeichert, bis sie dort gelöscht werden.\n" +
            "- Löschen: Auf der Seite «Gespräche» löscht «Löschen» auf der Karte des Gesprächs dieses Gespräch in Ratio, samt seinen Einträgen " +
            "im Protokoll der Aktionen; was auf der Seite «Gedächtnis» steht, bleibt und wird dort gelöscht, ausser offenen Vermutungen aus diesem Gespräch: Sie verschwinden mit ihm, eine vermutete Gewohnheit erst, wenn weniger als zwei ihrer Nachrichten übrig sind.\n" +
            "- Notruf: 112\n");
    }

    [Test]
    public void Without_a_known_time_the_state_names_no_number_for_conversations()
    {
        var state = StateOf(ConversationSkills.Build(false, "Scripted", Numbers, null, true, true));

        var line = state.Split('\n').Single(text => text.StartsWith("- Merken: Dieses Gespräch", StringComparison.Ordinal));
        line.ShouldContain("nicht bekannt");
        line[..line.IndexOf("Was gemerkt", StringComparison.Ordinal)].Any(char.IsDigit).ShouldBeFalse();
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void A_missing_value_leaves_its_line_out(string? missing)
    {
        var state = StateOf(ConversationSkills.Build(true, missing, missing ?? string.Empty, KeptDays, true, true));

        state.ShouldNotContain(ConversationSkillsTexts.Provider.Trim());
        state.ShouldNotContain(ConversationSkillsTexts.Emergency.Trim());
        state.ShouldContain(ConversationSkillsTexts.OfferSeen);
        state.ShouldNotContain(ConversationSkillsTexts.OfferOpen);
    }

    [Test]
    public void Without_the_house_the_state_says_there_is_no_button()
    {
        var state = StateOf(ConversationSkills.Build(false, "Scripted", Numbers, KeptDays, true, false));

        state.ShouldContain("- Knopf zu «Über mich»: nein\n");
    }

    [TestCase(true)]
    [TestCase(false)]
    public void What_stays_on_the_about_me_card_is_said_only_with_the_house_connected(bool connected)
    {
        var state = StateOf(ConversationSkills.Build(false, "Scripted", Numbers, KeptDays, connected, false));

        state.Contains(ConversationSkillsTexts.AboutMeKept, StringComparison.Ordinal).ShouldBe(connected);
    }

    [Test]
    public void The_first_skill_holds_the_wording_of_the_opening_and_the_end()
    {
        var skill = ConversationSkills.Texts[0];

        skill.ShouldContain(
            "> Hallo, ich bin Ratio, eine KI. Ich möchte dich kennenlernen, damit ich dir wirklich nützen kann. Dazu habe ich höchstens fünf " +
            "kurze Fragen. Alles ist freiwillig: «weiter» überspringt, «genug» beendet. Was du schreibst, geht an den KI-Dienst, über den ich " +
            "laufe, das ist <Name aus «Stand»>. Wie lange was gespeichert bleibt, sage ich dir, wenn du fragst. Ich sage du; wenn dir Sie " +
            "lieber ist, sag es.\n");
        skill.ShouldContain(
            "> Danke, <Rufname>. Mit dem Knopf unten kommst du zu «Über mich» und siehst, was ich verstanden habe. Ändere dort, was nicht " +
            "stimmt; gespeichert ist es erst, wenn du auf Speichern klickst. Wenn dich an meiner Art etwas stört, sag es einfach. Du kannst " +
            "mich jetzt alles fragen, zum Beispiel nach dem Wetter.\n");
        skill.ShouldContain(ConversationSkillsTexts.AboutMeButton[2..]);
        skill[skill.IndexOf("> Danke", StringComparison.Ordinal)..].ShouldContain(ConversationSkillsTexts.ClosingMark);
        OnboardingQuestions.StillAsks(skill[skill.IndexOf("> Danke", StringComparison.Ordinal)..skill.IndexOf("nach dem Wetter.", StringComparison.Ordinal)])
            .ShouldBeFalse();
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
        ConversationSkills.HoldsOffer("Ich habe höchstens fünf kurze Fragen.").ShouldBeTrue();
        ConversationSkills.HoldsOffer("Dazu habe ich höchstens fünf kurze Fragen, wenn es Ihnen recht ist.").ShouldBeTrue();
        ConversationSkills.HoldsOffer("Ein paar kurze Fragen, höchstens fünf, helfen mir.").ShouldBeTrue();
        ConversationSkills.HoldsOffer("Ich möchte dich kennenlernen, damit ich dir wirklich nützen kann.").ShouldBeTrue();
        ConversationSkills.HoldsOffer("Ich möchte Sie kennenlernen, damit ich Ihnen wirklich nützen kann.").ShouldBeTrue();
        ConversationSkills.HoldsOffer("Das dauert höchstens fünf Minuten.").ShouldBeFalse();
        ConversationSkills.HoldsOffer("Entwurf: «Ich möchte dich kennenlernen.»").ShouldBeFalse();
        ConversationSkills.HoldsOffer("Guten Tag. Womit kann ich helfen?").ShouldBeFalse();
    }

    private static string StateOf(string block) => block[block.IndexOf(ConversationSkillsTexts.StateHeading, StringComparison.Ordinal)..];
}
