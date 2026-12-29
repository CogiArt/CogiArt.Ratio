// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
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

    /// <summary>This read with the entries of an earlier one that it does not hold itself, for showing their texts only.</summary>
    /// <param name="before">The earlier read, or null</param>
    /// <param name="followed">The entries worth a text</param>
    public SourceRead WithTextsOf(SourceRead? before, IReadOnlySet<Guid> followed)
    {
        if (State != OpenItemReadState.Read || before is null)
        {
            return this;
        }

        var own = Entries.Select(entry => entry.ExternalId).ToHashSet();
        var kept = before.Entries.Where(entry => followed.Contains(entry.ExternalId) && !own.Contains(entry.ExternalId)).ToList();
        if (kept.Count == 0)
        {
            return this;
        }

        var names = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var given in new[] { before.Names, Names }.OfType<IReadOnlyDictionary<string, string>>())
        {
            ReadableNames.Add(names, ReadableNames.Clean(given));
        }

        return this with { Entries = [.. Entries, .. kept], Names = names.Count == 0 ? Names : ReadableNames.ForOwner(names) };
    }

    public override string ToString() => $"{nameof(SourceRead)} ({Source}, {State}, {Entries.Count})";
}
