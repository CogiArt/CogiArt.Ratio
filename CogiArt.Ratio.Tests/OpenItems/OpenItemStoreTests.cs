// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.OpenItems;
using CogiArt.Ratio.Api.Domain.OpenItems;
using CogiArt.Ratio.Api.Infrastructure.Persistence.OpenItems;
using CogiArt.Ratio.Tests.Integration;
using Shouldly;

namespace CogiArt.Ratio.Tests.OpenItems;

/// <summary>When a line begins, ends, comes back and is deleted.</summary>
[TestFixture]
[NonParallelizable]
public class OpenItemStoreTests
{
    private const int Owner = 1;
    private static readonly DateTimeOffset Start = new(2027, 1, 5, 8, 0, 0, TimeSpan.Zero);
    private readonly Guid _id = Guid.NewGuid();
    private SteppedClock _clock = null!;

    [SetUp]
    public async Task ResetAsync()
    {
        await TestDatabase.ResetAsync();
        _clock = new SteppedClock(Start);
    }

    [Test]
    public async Task Only_an_end_the_app_stated_ends_a_line()
    {
        await NoteAsync(SourceEntryState.Open);

        await NoteAsync(SourceEntryState.Unclear);
        await NoteAsync(new SourceRead(OpenItemSource.Dictor, OpenItemReadState.Read, Start.UtcDateTime, []));
        await NoteAsync(new SourceRead(OpenItemSource.Dictor, OpenItemReadState.NotReached, Start.UtcDateTime, [Entry(SourceEntryState.Ended)]));
        (await SingleAsync()).End.ShouldBeNull();

        await NoteAsync(SourceEntryState.Ended);
        (await SingleAsync()).End.ShouldBe(OpenItemEnd.ReadDone);
        (await DecideAsync(OpenItemDecision.Undo)).ShouldBe(OpenItemOutcome.NotAllowed);
        await NoteAsync(SourceEntryState.Open);
        (await SingleAsync()).End.ShouldBeNull();
    }

    [Test]
    public async Task An_entry_that_was_never_open_makes_no_line()
    {
        await NoteAsync(SourceEntryState.Ended);
        await NoteAsync(SourceEntryState.Unclear);

        (await ListAsync()).ShouldBeEmpty();
    }

    [TestCase(OpenItemDecision.Done, OpenItemEnd.DoneByOwner)]
    [TestCase(OpenItemDecision.NotNeeded, OpenItemEnd.NotNeeded)]
    public async Task The_owners_word_holds_against_the_app_and_can_be_undone(OpenItemDecision decision, OpenItemEnd end)
    {
        await NoteAsync(SourceEntryState.Open);

        (await DecideAsync(decision)).ShouldBe(OpenItemOutcome.Decided);
        await NoteAsync(SourceEntryState.Open);
        (await SingleAsync()).End.ShouldBe(end);
        (await DecideAsync(decision)).ShouldBe(OpenItemOutcome.NotAllowed);

        (await DecideAsync(OpenItemDecision.Undo)).ShouldBe(OpenItemOutcome.Decided);
        var item = await SingleAsync();
        (item.End, item.EndedUtc).ShouldBe((null, null));
        (await DecideAsync(OpenItemDecision.Undo)).ShouldBe(OpenItemOutcome.NotAllowed);
    }

    [Test]
    public async Task An_unknown_or_foreign_line_is_not_found()
    {
        await NoteAsync(SourceEntryState.Open);
        var id = (await SingleAsync()).Id;

        await using var context = TestDatabase.CreateContext();
        var store = new OpenItemStore(context, _clock);
        (await store.DecideAsync(Owner, Guid.NewGuid(), OpenItemDecision.Done, CancellationToken.None)).ShouldBe(OpenItemOutcome.NotFound);
        (await store.DecideAsync(Owner + 1, id, OpenItemDecision.Done, CancellationToken.None)).ShouldBe(OpenItemOutcome.NotFound);
    }

    [Test]
    public async Task An_untouched_line_runs_out_after_thirty_days_and_comes_back_only_by_the_owner()
    {
        await NoteAsync(SourceEntryState.Open);
        _clock.Now = Start.AddDays(29);
        await NoteAsync(SourceEntryState.Open);
        (await SingleAsync()).End.ShouldBeNull();

        _clock.Now = Start.AddDays(30);
        await NoteAsync(SourceEntryState.Open);
        (await SingleAsync()).End.ShouldBe(OpenItemEnd.Expired);
        await NoteAsync(SourceEntryState.Open);
        (await SingleAsync()).End.ShouldBe(OpenItemEnd.Expired);

        await DecideAsync(OpenItemDecision.Undo);
        await NoteAsync(SourceEntryState.Open);
        (await SingleAsync()).End.ShouldBeNull();
    }

    [Test]
    public async Task A_line_with_a_deadline_stays_fourteen_days_past_it_and_a_moved_deadline_counts()
    {
        await NoteAsync(SourceEntryState.Open, new DateOnly(2027, 3, 1));
        _clock.Now = new DateTimeOffset(2027, 3, 14, 23, 0, 0, TimeSpan.Zero);
        await NoteAsync(SourceEntryState.Open, new DateOnly(2027, 3, 1));
        (await SingleAsync()).End.ShouldBeNull();
        await NoteAsync(SourceEntryState.Open, new DateOnly(2027, 4, 1));
        _clock.Now = new DateTimeOffset(2027, 3, 20, 0, 0, 0, TimeSpan.Zero);
        await NoteAsync(SourceEntryState.Open, new DateOnly(2027, 4, 1));
        (await SingleAsync()).End.ShouldBeNull();
        _clock.Now = new DateTimeOffset(2027, 4, 15, 0, 0, 0, TimeSpan.Zero);
        await NoteAsync(SourceEntryState.Open, new DateOnly(2027, 4, 1));
        (await SingleAsync()).End.ShouldBe(OpenItemEnd.Expired);
    }

    [Test]
    public async Task Undo_keeps_a_line_until_after_its_deadline()
    {
        var due = new DateOnly(2027, 6, 1);
        await NoteAsync(SourceEntryState.Open, due);
        await DecideAsync(OpenItemDecision.Done);
        await DecideAsync(OpenItemDecision.Undo);

        _clock.Now = new DateTimeOffset(2027, 6, 14, 0, 0, 0, TimeSpan.Zero);
        await NoteAsync(SourceEntryState.Open, due);
        (await SingleAsync()).End.ShouldBeNull();
    }

    [Test]
    public async Task The_last_day_of_the_calendar_is_a_deadline_like_any_other()
    {
        await NoteAsync(SourceEntryState.Open, DateOnly.MaxValue);

        (await SingleAsync()).DueOn.ShouldBe(DateOnly.MaxValue);
        await DecideAsync(OpenItemDecision.Done);
        (await DecideAsync(OpenItemDecision.Undo)).ShouldBe(OpenItemOutcome.Decided);
    }

    [Test]
    public async Task What_the_owner_put_away_is_kept_while_its_app_is_away_and_while_a_note_can_come_back()
    {
        var note = Entry(SourceEntryState.Open);
        await NoteAsync(new SourceRead(OpenItemSource.Auditus, OpenItemReadState.Read, Start.UtcDateTime, [note]));
        await DecideAsync(OpenItemDecision.NotNeeded);
        var nothing = new SourceRead(OpenItemSource.Auditus, OpenItemReadState.Read, Start.UtcDateTime, []);

        _clock.Now = Start.AddDays(60);
        await NoteAsync(nothing);
        (await SingleAsync()).End.ShouldBe(OpenItemEnd.NotNeeded);
        _clock.Now = Start.AddDays(200);
        await NoteAsync(nothing with { State = OpenItemReadState.NotReached });
        (await SingleAsync()).End.ShouldBe(OpenItemEnd.NotNeeded);
        await NoteAsync(nothing);
        (await ListAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task A_deadline_long_past_makes_no_line()
    {
        await NoteAsync(SourceEntryState.Open, new DateOnly(2026, 12, 20));

        (await ListAsync()).ShouldBeEmpty();
    }

    [Test]
    public async Task An_ended_line_is_deleted_after_thirty_days_unless_the_app_still_lists_it_as_open()
    {
        await NoteAsync(SourceEntryState.Open);
        await DecideAsync(OpenItemDecision.NotNeeded);
        _clock.Now = Start.AddDays(31);
        await NoteAsync(SourceEntryState.Open);
        (await SingleAsync()).End.ShouldBe(OpenItemEnd.NotNeeded);

        _clock.Now = Start.AddDays(62);
        await NoteAsync(new SourceRead(OpenItemSource.Dictor, OpenItemReadState.Read, Start.UtcDateTime, []));
        (await ListAsync()).ShouldBeEmpty();
    }

    private SourceEntry Entry(SourceEntryState state, DateOnly? dueOn = null) =>
        new(_id, state, OpenItemKind.DraftWaiting, "Offer", null, Start.UtcDateTime, dueOn);

    private Task NoteAsync(SourceEntryState state, DateOnly? dueOn = null) =>
        NoteAsync(new SourceRead(OpenItemSource.Dictor, OpenItemReadState.Read, Start.UtcDateTime, [Entry(state, dueOn)]));

    private async Task NoteAsync(SourceRead read)
    {
        await using var context = TestDatabase.CreateContext();
        await new OpenItemStore(context, _clock).NoteAsync(Owner, [read], CancellationToken.None);
    }

    private async Task<OpenItemOutcome> DecideAsync(OpenItemDecision decision)
    {
        var id = (await SingleAsync()).Id;
        await using var context = TestDatabase.CreateContext();
        return await new OpenItemStore(context, _clock).DecideAsync(Owner, id, decision, CancellationToken.None);
    }

    private async Task<IReadOnlyList<OpenItem>> ListAsync()
    {
        await using var context = TestDatabase.CreateContext();
        return await new OpenItemStore(context, _clock).ListAsync(Owner, CancellationToken.None);
    }

    private async Task<OpenItem> SingleAsync() => (await ListAsync()).ShouldHaveSingleItem();
}
