// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.OpenItems;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.OpenItems;
using Shouldly;

namespace CogiArt.Ratio.Tests.OpenItems;

/// <summary>What an earlier read lends to a later one: texts of followed lines and the names in them, nothing else.</summary>
[TestFixture]
public class SourceReadTests
{
    private static readonly DateTime Now = new(2027, 1, 5, 8, 0, 0, DateTimeKind.Utc);
    private static readonly Guid Connection = Guid.NewGuid();
    private static readonly SourceEntry Earlier = Entry("NAME-0001 wrote");
    private static readonly SourceEntry Fresh = Entry("NAME-0002 wrote");

    [Test]
    public void A_followed_line_keeps_its_text_and_name_but_not_its_kind()
    {
        var before = Read(Earlier, new() { ["NAME-0001"] = "Vera Example", ["NAME-0003"] = "Otto Example" });
        before = before with { Entries = [Earlier with { Link = "https://old.example/orders/1" }] };

        var read = Read(Fresh, new() { ["NAME-0002"] = "Ida Example" }).WithTextsOf(before, new HashSet<Guid> { Earlier.ExternalId });

        read.Entries.ShouldBe([Fresh, Earlier with { Kind = null }]);
        read.Names.ShouldBe(new Dictionary<string, string> { ["NAME-0002"] = "Ida Example", ["NAME-0001"] = "Vera Example" }, ignoreOrder: true);
    }

    [Test]
    public void The_names_of_this_read_are_never_pushed_out()
    {
        var many = Enumerable.Range(3, ReadableNames.MaxEntries).ToDictionary(number => $"NAME-{number:0000}", number => $"Person {number}");
        many["NAME-0001"] = "Vera Example";

        var read = Read(Fresh, new() { ["NAME-0002"] = "Ida Example" }).WithTextsOf(Read(Earlier, many), new HashSet<Guid> { Earlier.ExternalId });

        read.Names!.Count.ShouldBe(2);
        read.Names["NAME-0002"].ShouldBe("Ida Example");
    }

    [Test]
    public void A_placeholder_with_two_values_is_unknown()
    {
        var fresh = Entry("NAME-0001 wrote too");

        var read = Read(fresh, new() { ["NAME-0001"] = "Ida Example" })
            .WithTextsOf(Read(Earlier, new() { ["NAME-0001"] = "Vera Example" }), new HashSet<Guid> { Earlier.ExternalId });

        read.Names!["NAME-0001"].ShouldBeEmpty();
    }

    [Test]
    public void Nothing_is_kept_when_only_one_read_gave_names_or_the_line_is_no_longer_followed()
    {
        var followed = new HashSet<Guid> { Earlier.ExternalId };
        var named = Read(Earlier, new() { ["NAME-0001"] = "Vera Example" });
        var fresh = Read(Fresh, null);

        fresh.WithTextsOf(named, followed).ShouldBeSameAs(fresh);
        fresh.WithTextsOf(Read(Earlier, null), new HashSet<Guid>()).ShouldBeSameAs(fresh);
        fresh.WithTextsOf(null, followed).ShouldBeSameAs(fresh);
    }

    [Test]
    public void Nothing_is_kept_over_another_connection_even_when_the_placeholder_is_the_same()
    {
        var before = Read(Earlier, new() { ["NAME-0001"] = "Vera Example" });
        var fresh = Read(Fresh, new() { ["NAME-0002"] = "Ida Example" }) with { ConnectionId = Guid.NewGuid() };

        fresh.WithTextsOf(before, new HashSet<Guid> { Earlier.ExternalId }).ShouldBeSameAs(fresh);
    }

    private static SourceEntry Entry(string title) => new(Guid.NewGuid(), SourceEntryState.Open, OpenItemKind.Message, title, null, Now, null);

    private static SourceRead Read(SourceEntry entry, Dictionary<string, string>? names) =>
        new(OpenItemSource.Auditus, OpenItemReadState.Read, Now, [entry], Names: names, ConnectionId: Connection);
}
