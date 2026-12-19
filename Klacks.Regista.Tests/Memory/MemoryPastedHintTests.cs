// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Application.Memory;
using Klacks.Regista.Api.Application.Orchestration;
using Klacks.Regista.Api.Domain.Memory;
using Shouldly;

namespace Klacks.Regista.Tests.Memory;

/// <summary>
/// The content-free flag of Night decision 23: pasted or unclassified text of the newest message names a keyword of an unselected anchored item.
/// </summary>
[TestFixture]
public class MemoryPastedHintTests
{
    private const string Atlas = "Atlas";

    private static MemoryItem Item(MemoryKind kind) => new() { Id = Guid.NewGuid(), Kind = kind, Keywords = [Atlas] };

    private static IReadOnlyList<MessageSegment> Newest(MessageSegmentKind kind) => [new MessageSegment(kind, "mail about Atlas")];

    [Test]
    public void True_when_pasted_text_names_an_unselected_anchored_item()
    {
        MemoryPastedHint.AnySkipped([Item(MemoryKind.Project)], Newest(MessageSegmentKind.Pasted), new HashSet<Guid>()).ShouldBeTrue();
    }

    [Test]
    public void False_when_that_item_was_selected()
    {
        var item = Item(MemoryKind.Decision);

        MemoryPastedHint.AnySkipped([item], Newest(MessageSegmentKind.Pasted), new HashSet<Guid> { item.Id }).ShouldBeFalse();
    }

    [Test]
    public void False_for_a_keyword_of_an_always_on_item()
    {
        MemoryPastedHint.AnySkipped([Item(MemoryKind.Rule)], Newest(MessageSegmentKind.Pasted), new HashSet<Guid>()).ShouldBeFalse();
    }

    [Test]
    public void True_for_unclassified_text()
    {
        MemoryPastedHint.AnySkipped([Item(MemoryKind.Project)], Newest(MessageSegmentKind.Unclassified), new HashSet<Guid>()).ShouldBeTrue();
    }

    [Test]
    public void Speech_of_the_newest_message_never_sets_the_flag()
    {
        MemoryPastedHint.AnySkipped([Item(MemoryKind.Project)], Newest(MessageSegmentKind.Speech), new HashSet<Guid>()).ShouldBeFalse();
    }
}
