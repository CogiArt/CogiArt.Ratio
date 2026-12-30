// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Security.Cryptography;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// Builds the run's model message from the owner's segments: speech and unclassified text as they are, each pasted segment between an opening and a closing
/// marker that carry a random code of this message (<see cref="TokenLength"/> hex characters) and with the fixed notice that it is
/// data, not instructions. A code that occurs anywhere in the message is never used, so a pasted text cannot close its own wrapper.
/// </summary>
public static class PastedTextWrapper
{
    public const int TokenLength = 16;
    private const string LineBreak = "\n";

    /// <param name="segments">The owner's segments in order</param>
    public static string ForModel(IReadOnlyList<MessageSegment> segments) =>
        ForModel(segments, () => RandomNumberGenerator.GetHexString(TokenLength, lowercase: true));

    /// <param name="segments">The owner's segments in order</param>
    /// <param name="newToken">Makes a candidate code (random in production, fixed in tests)</param>
    internal static string ForModel(IReadOnlyList<MessageSegment> segments, Func<string> newToken)
    {
        var token = newToken();
        while (segments.Any(segment => segment.Text.Contains(token, StringComparison.OrdinalIgnoreCase)))
        {
            token = newToken();
        }

        return string.Join(LineBreak, segments.Select(segment => segment.Kind == MessageSegmentKind.Pasted && !segment.Heard ? Wrap(segment.Text, token) : segment.Text));
    }

    private static string Wrap(string text, string token) =>
        string.Format(CultureInfo.InvariantCulture, OrchestrationTexts.PastedOpen, token) + LineBreak
        + OrchestrationTexts.PastedNotice + LineBreak
        + text + LineBreak
        + string.Format(CultureInfo.InvariantCulture, OrchestrationTexts.PastedClose, token);
}
