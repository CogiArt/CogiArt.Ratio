// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using CogiArt.Ratio.Api.Application.Memory;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// The conversation skills in the system prompt: the heading that puts them below the rules, the German skill texts (embedded from
/// <c>Skills/*.md</c>) and the state the program knows (<see cref="ConversationSkillsTexts"/>). Whether a run gets the block is decided
/// by <see cref="OrchestrationRunLoop"/>.
/// </summary>
public static class ConversationSkills
{
    private const string ResourceFormat = "skills/{0}.md";
    private const char LineBreak = '\n';

    private static readonly string[] Names = ["kennenlernen", "im-moment-fragen", "nein-annehmen", "schweigen", "hinweis-geben"];

    /// <summary>The skill texts in the order of the prompt.</summary>
    public static IReadOnlyList<string> Texts { get; } = Names.Select(Read).ToList();

    /// <summary>True when Ratio's message holds the offer to get to know the person.</summary>
    /// <param name="answer">A message of Ratio</param>
    public static bool HoldsOffer(string answer) =>
        ConversationSkillsTexts.OfferMarks.Any(mark => answer.Contains(mark, StringComparison.OrdinalIgnoreCase));

    /// <param name="offerSeen">True when the offer already stands in this conversation</param>
    /// <param name="provider">The display name of the provider of this run; without one its line is left out</param>
    /// <param name="emergencyNumbers">The configured emergency numbers; empty leaves the line out</param>
    /// <param name="keptDays">How long conversations live, or null while that is not known</param>
    /// <param name="paired">True when Ratio is paired with the house, whose privacy page stands below</param>
    /// <param name="aboutMeButton">True when the card that leads to «About me» will stand below the conversation</param>
    public static string Build(bool offerSeen, string? provider, string emergencyNumbers, int? keptDays, bool paired, bool aboutMeButton)
    {
        var block = new StringBuilder(ConversationSkillsTexts.Heading).Append(LineBreak).Append(LineBreak);
        foreach (var text in Texts)
        {
            block.Append(text).Append(LineBreak);
        }

        return block.Append(State(offerSeen, provider, emergencyNumbers, keptDays, paired, aboutMeButton)).ToString();
    }

    private static string State(bool offerSeen, string? provider, string emergencyNumbers, int? keptDays, bool paired, bool aboutMeButton)
    {
        var state = new StringBuilder(ConversationSkillsTexts.StateHeading).Append(LineBreak)
            .Append(offerSeen ? ConversationSkillsTexts.OfferSeen : ConversationSkillsTexts.OfferOpen).Append(LineBreak)
            .Append(ConversationSkillsTexts.NoFreeQuestion).Append(LineBreak)
            .Append(ConversationSkillsTexts.NoForeignText).Append(LineBreak);
        AppendNamed(state, ConversationSkillsTexts.Provider, provider);
        state.Append(paired ? ConversationSkillsTexts.PrivacyPage : ConversationSkillsTexts.NoPrivacyPage).Append(LineBreak)
            .Append(aboutMeButton ? ConversationSkillsTexts.AboutMeButton : ConversationSkillsTexts.NoAboutMeButton).Append(LineBreak);
        state.Append(ConversationSkillsTexts.Remembering(keptDays)).Append(LineBreak)
            .Append(ConversationSkillsTexts.Deleting).Append(LineBreak);
        AppendNamed(state, ConversationSkillsTexts.Emergency, emergencyNumbers);
        return state.ToString();
    }

    private static void AppendNamed(StringBuilder state, string label, string? value)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            state.Append(label).Append(MemoryQuote.Normalize(value)).Append(LineBreak);
        }
    }

    private static string Read(string name)
    {
        var resource = string.Format(CultureInfo.InvariantCulture, ResourceFormat, name);
        using var stream = typeof(ConversationSkills).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The embedded text {resource} is missing.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
