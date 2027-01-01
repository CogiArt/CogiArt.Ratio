// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.Json.Nodes;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Which search words count as holding a name placeholder: every kind of Auditus, also when a model wrote it with another separator,
/// without one or with more digits; words that only look alike pass. All values are invented.
/// </summary>
[TestFixture]
public class SearchQueryTests
{
    [TestCase("NAME-0001")]
    [TestCase("name-0012-2 Fahrplan")]
    [TestCase("NAME-0001s Adresse")]
    [TestCase("NAME 0001")]
    [TestCase("Mail an NAME_0001")]
    [TestCase("NAME\u22120001")]
    [TestCase("NAME\u20130001")]
    [TestCase("NAME - 0001")]
    [TestCase("NAME0001")]
    [TestCase("mail0002 Adresse")]
    [TestCase("TEL-00031")]
    [TestCase("URL_000412")]
    [TestCase("IBAN 0005")]
    [TestCase("(AHV0006)")]
    [TestCase("x_REF-0007_2")]
    [TestCase("REF-2024")]
    [TestCase("ADDR-0008 Fahrplan")]
    [TestCase("addr 0008")]
    [TestCase("\uff2e\uff21\uff2d\uff25\uff0d\uff10\uff10\uff10\uff11")]
    public void A_placeholder_is_refused_however_it_is_written(string words) =>
        SearchQuery.Refusal(Query(words)).ShouldBe(OrchestrationTexts.SearchWordsHoldPlaceholder);

    [TestCase("ISO-9001")]
    [TestCase("ISO 9001")]
    [TestCase("WM-2026")]
    [TestCase("WM 2026")]
    [TestCase("CVE-2024-1234")]
    [TestCase("HOTEL-2024 Programm")]
    [TestCase("Hotel 2024")]
    [TestCase("Name 12")]
    [TestCase("NAME-001")]
    [TestCase("Vorname 2024")]
    [TestCase("IBAN Aufbau Schweiz")]
    [TestCase("ADDRESS-0001")]
    public void Words_that_only_look_alike_pass(string words) => SearchQuery.Refusal(Query(words)).ShouldBeNull();

    private static JsonObject Query(string words) => new() { [SearchProtocol.QueryArgument] = words };
}
