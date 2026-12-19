// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using Klacks.Regista.Api.Domain.Constants;

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// The check that a quote of the pass really stands in the owner's speech: both with whitespace collapsed, then an exact ordinal match
/// (no language rule, no case folding); a quote shorter than <see cref="MemoryLimits.QuoteMinChars"/> after that never counts. The same normalisation keys the duplicate check of texts.
/// </summary>
public static partial class MemoryQuote
{
    private const string Space = " ";

    /// <param name="text">Any text</param>
    public static string Normalize(string text) => Whitespace().Replace(text, Space).Trim();

    /// <param name="quote">The quote from the pass</param>
    /// <param name="normalizedSpeech">The owner's speech, already normalised</param>
    public static bool Occurs(string quote, string normalizedSpeech)
    {
        var normalized = Normalize(quote);
        return normalized.Length >= MemoryLimits.QuoteMinChars && normalizedSpeech.Contains(normalized, StringComparison.Ordinal);
    }

    /// <param name="text">A stored or proposed text</param>
    public static string DuplicateKey(string text) => Normalize(text).ToUpperInvariant();

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
