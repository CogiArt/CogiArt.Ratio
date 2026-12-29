// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.OpenItems;

namespace CogiArt.Ratio.Api.Application.OpenItems;


/// <summary>
/// The last read of one app.
/// </summary>
/// <param name="Source">The app</param>
/// <param name="State">How the last read ended</param>
/// <param name="ReadUtc">When the entries were read; older than the last attempt when that one failed, null when never</param>
/// <param name="Entries">The entries of the last read that succeeded</param>
/// <param name="HasMore">Whether the app has more entries than it listed</param>
/// <param name="Names">The names the app gave beside its answers, for the owner's eyes only; null when it gave none</param>
public sealed record SourceRead(
    OpenItemSource Source, OpenItemReadState State, DateTime? ReadUtc, IReadOnlyList<SourceEntry> Entries, bool HasMore = false,
    IReadOnlyDictionary<string, string>? Names = null)
{
    public static SourceRead Without(OpenItemSource source, OpenItemReadState state) => new(source, state, null, []);

    public override string ToString() => $"{nameof(SourceRead)} ({Source}, {State}, {Entries.Count})";
}
