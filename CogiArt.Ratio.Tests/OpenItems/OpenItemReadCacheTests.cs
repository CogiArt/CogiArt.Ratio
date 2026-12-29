// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.OpenItems;
using CogiArt.Ratio.Api.Domain.OpenItems;
using Shouldly;

namespace CogiArt.Ratio.Tests.OpenItems;

/// <summary>At most one read a minute, one read for pages opened together, and the last lines stay when an app is away.</summary>
[TestFixture]
public class OpenItemReadCacheTests
{
    private static readonly DateTimeOffset Start = new(2027, 1, 5, 8, 0, 0, TimeSpan.Zero);
    private static readonly SourceEntry Entry =
        new(Guid.NewGuid(), SourceEntryState.Open, OpenItemKind.DraftWaiting, "Offer", null, Start.UtcDateTime, null);

    [Test]
    public async Task A_second_read_within_two_minutes_asks_no_app()
    {
        var clock = new SteppedClock(Start);
        var cache = new OpenItemReadCache(clock);
        var asked = 0;

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => cache.GetAsync(1, Ask, CancellationToken.None)));
        clock.Now = Start.AddSeconds(119);
        await cache.GetAsync(1, Ask, CancellationToken.None);
        asked.ShouldBe(1);
        clock.Now = Start.AddSeconds(120);
        await cache.GetAsync(1, Ask, CancellationToken.None);
        asked.ShouldBe(2);
        await cache.GetAsync(2, Ask, CancellationToken.None);
        asked.ShouldBe(3);

        async Task<IReadOnlyList<SourceRead>> Ask()
        {
            asked++;
            await Task.Yield();
            return [];
        }
    }

    [Test]
    public async Task An_app_that_is_away_keeps_its_last_lines_and_their_time()
    {
        var clock = new SteppedClock(Start);
        var cache = new OpenItemReadCache(clock);
        await cache.GetAsync(1, () => Read(new SourceRead(OpenItemSource.Dictor, OpenItemReadState.Read, Start.UtcDateTime, [Entry])), CancellationToken.None);
        clock.Now = Start.AddMinutes(5);

        var away = await cache.GetAsync(1, () => Read(SourceRead.Without(OpenItemSource.Dictor, OpenItemReadState.NotReached)), CancellationToken.None);

        var read = away.ShouldHaveSingleItem();
        (read.State, read.ReadUtc).ShouldBe((OpenItemReadState.NotReached, Start.UtcDateTime));
        read.Entries.ShouldBe([Entry]);
        clock.Now = Start.AddMinutes(10);
        (await cache.GetAsync(1, () => Read(SourceRead.Without(OpenItemSource.Dictor, OpenItemReadState.NotConnected)), CancellationToken.None))
            .ShouldHaveSingleItem().Entries.ShouldBeEmpty();
    }

    private static Task<IReadOnlyList<SourceRead>> Read(SourceRead read) => Task.FromResult<IReadOnlyList<SourceRead>>([read]);
}
