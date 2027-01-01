// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json;
using System.Text.RegularExpressions;
using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Tests.Architecture;
using Shouldly;

namespace CogiArt.Ratio.Tests.AboutMe;

/// <summary>
/// The text that tells the owner what goes to the AI provider names the fields of the card «About me» as the card names them: first
/// every field Ratio asks the house for, then every field it does not ask for, in all four languages.
/// </summary>
[TestFixture]
public class OwnerDetailsPrivacyTextTests
{
    private const string PrivacyKey = "ai-settings.provider.privacy";
    private const string CardTitleKey = "app-link.about-me.title";
    private const string FieldKeyPrefix = "app-link.about-me.field.";
    private const string SectionPrefix = "me-";
    private const string LabelHintStart = " (";

    [Test]
    public void Every_requested_field_is_named_before_the_fields_that_are_not_sent([Values("de", "en", "fr", "it")] string language)
    {
        var card = Texts("common", "CogiArt.Common", "CogiArt.Common.Ui", "src", "app-link", "i18n", language + ".json");
        var privacy = Texts("CogiArt.Ratio.Ui", "src", "i18n", language + ".json")[PrivacyKey];
        var start = privacy.IndexOf(card[CardTitleKey], StringComparison.Ordinal);
        start.ShouldBeGreaterThanOrEqualTo(0);

        var sent = RatioAboutMe.Requested.Select(kind => Position(privacy, card, kind, start)).ToList();
        var kept = AboutMeKinds.Shown.Except(RatioAboutMe.Requested).Select(kind => Position(privacy, card, kind, start)).ToList();

        sent.Max().ShouldBeLessThan(kept.Min());
    }

    private static int Position(string privacy, Dictionary<string, string> card, AboutMeKind kind, int start)
    {
        var label = card[FieldKeyPrefix + AboutMeKinds.Section(kind)[SectionPrefix.Length..]].Split(LabelHintStart)[0];
        var named = Regex.Match(privacy[start..], $@"[«“""]\s*{Regex.Escape(label)}\s*[»”""]");
        var position = named.Success ? start + named.Index : -1;
        position.ShouldBeGreaterThanOrEqualTo(0, $"the field «{label}» is not named");
        return position;
    }

    private static Dictionary<string, string> Texts(params string[] path) =>
        JsonSerializer.Deserialize<Dictionary<string, string>>(
            File.ReadAllText(Path.Combine([RepositoryPaths.ApiRoot(), "..", .. path])))!;
}
