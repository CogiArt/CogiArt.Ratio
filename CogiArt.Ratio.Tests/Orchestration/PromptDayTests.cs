// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Common.Api.McpClient.Run;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.McpClient.Store;
using CogiArt.Ratio.Api.Application.Orchestration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The day the model is told: exact to the day in the given zone, written the same in every culture, the last line of the system prompt
/// of a typed message, with and without connections, and really sent by a run.
/// </summary>
[TestFixture]
public class PromptDayTests
{
    private const string Zurich = "Europe/Zurich";
    private const string NewYork = "America/New_York";
    private const string AnyDay = "Monday, 1 March 2027 (2027-03-01), time zone Europe/Zurich";

    private static readonly McpClientCatalog NoApps = new([], []);

    [TestCase("2027-01-15T22:57:00Z", Zurich, "Friday, 15 January 2027 (2027-01-15), time zone Europe/Zurich")]
    [TestCase("2027-01-15T23:03:00Z", Zurich, "Saturday, 16 January 2027 (2027-01-16), time zone Europe/Zurich")]
    [TestCase("2027-01-16T04:57:00Z", NewYork, "Friday, 15 January 2027 (2027-01-15), time zone America/New_York")]
    [TestCase("2027-01-16T05:03:00Z", NewYork, "Saturday, 16 January 2027 (2027-01-16), time zone America/New_York")]
    [TestCase("2027-03-27T23:01:00Z", Zurich, "Sunday, 28 March 2027 (2027-03-28), time zone Europe/Zurich")]
    [TestCase("2027-03-28T21:59:00Z", Zurich, "Sunday, 28 March 2027 (2027-03-28), time zone Europe/Zurich")]
    [TestCase("2027-03-28T22:01:00Z", Zurich, "Monday, 29 March 2027 (2027-03-29), time zone Europe/Zurich")]
    [TestCase("2027-10-30T22:01:00Z", Zurich, "Sunday, 31 October 2027 (2027-10-31), time zone Europe/Zurich")]
    [TestCase("2027-10-31T22:59:00Z", Zurich, "Sunday, 31 October 2027 (2027-10-31), time zone Europe/Zurich")]
    [TestCase("2027-10-31T23:01:00Z", Zurich, "Monday, 1 November 2027 (2027-11-01), time zone Europe/Zurich")]
    public void The_day_is_the_one_of_the_zone(string instant, string zone, string expected)
    {
        PromptDay.Of(Instant(instant), TimeZoneInfo.FindSystemTimeZoneById(zone)).ShouldBe(expected);
    }

    [Test]
    public void The_text_is_the_same_for_the_whole_day()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(Zurich);
        var first = Instant("2027-02-28T23:00:00Z");

        Enumerable.Range(0, 24 * 60).Select(minute => PromptDay.Of(first.AddMinutes(minute), zone)).Distinct().ShouldBe([AnyDay]);
    }

    [Test]
    [SetCulture("de-CH")]
    public void Weekday_and_month_do_not_follow_the_culture()
    {
        PromptDay.Of(Instant("2027-03-01T12:00:00Z"), TimeZoneInfo.FindSystemTimeZoneById(Zurich)).ShouldBe(AnyDay);
    }

    [Test]
    public void A_zone_under_its_Windows_name_is_written_as_an_IANA_id()
    {
        PromptDay.Of(Instant("2027-03-01T12:00:00Z"), TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time"))
            .ShouldEndWith("time zone Europe/Berlin");
    }

    [Test]
    public void The_line_is_the_last_one_without_and_with_connections()
    {
        var catalog = new McpClientCatalog(
            [], [new McpClientConnectionState(Guid.NewGuid(), "dictor", "Dictor", true, McpClientConnectionStatus.Ok, false, 1, 0)]);

        foreach (var apps in new[] { NoApps, catalog })
        {
            var prompt = OrchestrationSystemPrompt.Build(apps, [], ["Keep answers short."], string.Empty, today: AnyDay);

            prompt.ShouldEndWith(Line(AnyDay) + Environment.NewLine);
            prompt.IndexOf(AnyDay, StringComparison.Ordinal).ShouldBeGreaterThan(
                prompt.IndexOf(OrchestrationTexts.ConnectionsHeader, StringComparison.Ordinal));
        }
    }

    [Test]
    public async Task A_run_sends_the_day_it_started_on_and_a_follow_up_the_new_day_but_the_memory_pass_none()
    {
        var zone = TimeZoneInfo.FindSystemTimeZoneById(NewYork);
        var local = new DateTime(DateOnly.FromDateTime(DateTime.UtcNow).AddDays(2), new TimeOnly(23, 59), DateTimeKind.Unspecified);
        var beforeMidnight = new DateTimeOffset(local, zone.GetUtcOffset(local));
        var clock = new SetClock(zone) { Now = beforeMidnight };
        await using var bed = await OrchestrationTestBed.StartAsync(connectPeer: false, services: collection =>
        {
            collection.RemoveAll<TimeProvider>();
            collection.AddSingleton<TimeProvider>(clock);
        });
        bed.Llm.ResolvingRunModel = () => clock.Now = beforeMidnight.AddMinutes(2);

        var first = await bed.RunAsync("What is on tomorrow?");
        var firstId = first.GetProperty("id").GetGuid();
        await bed.MemorySettledAsync(firstId);

        clock.Now.ShouldBe(beforeMidnight.AddMinutes(2));
        bed.Llm.Requests.Single().SystemPrompt.ShouldEndWith(Line(PromptDay.Of(beforeMidnight, zone)) + Environment.NewLine);
        bed.PassLlm.Requests.Single().SystemPrompt.ShouldNotContain(NewYork);

        await bed.IdleAsync();
        bed.Llm.ResolvingRunModel = null;
        clock.Now = beforeMidnight.AddHours(12);
        await bed.RunAsync("And the day after?", firstId);

        bed.Llm.Requests[^1].SystemPrompt.ShouldEndWith(Line(PromptDay.Of(clock.Now, zone)) + Environment.NewLine);
    }

    private static DateTimeOffset Instant(string text) => DateTimeOffset.Parse(text, CultureInfo.InvariantCulture);

    private static string Line(string day) => string.Format(CultureInfo.InvariantCulture, OrchestrationTexts.TodayLine, day);

    private sealed class SetClock(TimeZoneInfo zone) : TimeProvider
    {
        internal DateTimeOffset Now { get; set; }

        public override TimeZoneInfo LocalTimeZone => zone;

        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }
}
