// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Builds the pass input from the owner's own segments only (guard <c>MemoryPassInputGuardTests</c>): speech and heard text as written, every pasted
/// segment replaced by a marker numbered across the conversation; the newest message is the source, earlier messages are context, the
/// oldest dropped first while the input passes <see cref="MemoryLimits.PassMaxInputChars"/>; then the items with ids and kind: the always-on
/// items and at most <see cref="MemoryLimits.PassMaxSelected"/> anchored items selected by the owner's speech (<see cref="MemorySelection"/>),
/// never an item of origin pasted text of any kind (filtered before the selection runs: pasted words cannot steer the pass, so such an id is
/// no valid replacement). Rejected proposals never reach the input: the store keeps them from coming back.
/// </summary>
public static class MemoryPassInputBuilder
{
    private const string LineBreak = "\n";

    /// <param name="ownerMessages">The segments of the owner's messages of the conversation, oldest first; the last is the newest</param>
    /// <param name="activeItems">The owner's active items</param>
    /// <param name="rejections">The owner's recently rejected candidates; they are not written into the input</param>
    public static MemoryPassInput Build(
        IReadOnlyList<IReadOnlyList<MessageSegment>> ownerMessages, IReadOnlyList<MemoryItem> activeItems, IReadOnlyList<MemoryCandidate> rejections)
    {
        var eligible = activeItems.Where(item => !MemoryOrigins.IsPasted(item.Origin)).ToList();
        var listed = eligible.Where(item => !MemoryKinds.IsAnchored(item.Kind))
            .Concat(MemorySelection.Select(eligible, ownerMessages, MemoryLimits.PassMaxSelected).Matches.Select(match => match.Item))
            .ToList();
        var marker = 0;
        var rendered = new List<string>();
        var currentPasted = new Dictionary<int, string>();
        var currentSpeech = new List<string>();
        for (var index = 0; index < ownerMessages.Count; index++)
        {
            var current = index == ownerMessages.Count - 1;
            var parts = new List<string>();
            foreach (var segment in ownerMessages[index])
            {
                if (segment.IsOwnersRequest)
                {
                    parts.Add(segment.Text);
                    if (current)
                    {
                        currentSpeech.Add(segment.Text);
                    }

                    continue;
                }

                if (segment.Kind == MessageSegmentKind.Unclassified)
                {
                    continue;
                }

                marker++;
                parts.Add(string.Format(CultureInfo.InvariantCulture, MemoryTexts.PastedMarker, marker));
                if (current)
                {
                    currentPasted[marker] = segment.Text;
                }
            }

            rendered.Add(string.Join(LineBreak, parts));
        }

        var newest = rendered.Count > 0 ? rendered[^1] : string.Empty;
        var earlier = rendered.Take(Math.Max(0, rendered.Count - 1)).ToList();
        var lists = Lists(listed);
        while (earlier.Count > 0 && Length(earlier, newest, lists) > MemoryLimits.PassMaxInputChars)
        {
            earlier.RemoveAt(0);
        }

        var text = new StringBuilder();
        if (earlier.Count > 0)
        {
            text.Append(MemoryTexts.PassEarlierHeading).Append(LineBreak).Append(string.Join(LineBreak + LineBreak, earlier)).Append(LineBreak + LineBreak);
        }

        text.Append(MemoryTexts.PassCurrentHeading).Append(LineBreak).Append(newest).Append(LineBreak + LineBreak).Append(lists);
        var newestSegments = ownerMessages.Count > 0 ? ownerMessages[^1] : [];
        var typed = newestSegments.Where(segment => segment.Kind == MessageSegmentKind.Speech).Select(segment => segment.Text).ToList();
        if (!newestSegments.Any(segment => segment.Heard))
        {
            typed = [string.Join(LineBreak, typed)];
        }

        return new MemoryPassInput(
            text.ToString(),
            MemoryQuote.Normalize(string.Join(LineBreak, currentSpeech)),
            currentPasted,
            listed.Select(item => item.Id).ToHashSet(),
            listed.ToDictionary(item => item.Id, item => item.Kind),
            typed.Select(MemoryQuote.Normalize).ToList(),
            ownerMessages.Any(message => message.Any(segment => segment.Heard)));
    }

    private static int Length(List<string> earlier, string newest, string lists) =>
        earlier.Sum(message => message.Length) + newest.Length + lists.Length;

    private static string Lists(IReadOnlyList<MemoryItem> activeItems)
    {
        var active = activeItems.Select(item => string.Format(CultureInfo.InvariantCulture, MemoryTexts.PassItemLine, item.Id, item.Kind, item.Text)).ToList();
        return MemoryTexts.PassActiveHeading + LineBreak + (active.Count > 0 ? string.Join(LineBreak, active) : MemoryTexts.PassNone);
    }
}
