// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// The English sentence of a guess, as the second question was measured with it (<c>Every year: X</c>); the item of the owner's yes
/// is worded by <see cref="GuessItemText"/>.
/// </summary>
public static class GuessSentence
{
    private const string Format = "{0}: {1}";

    /// <param name="turn">The turn of the matter</param>
    /// <param name="matter">The matter</param>
    public static string Of(GuessTurn turn, string matter) =>
        string.Format(CultureInfo.InvariantCulture, Format, Phrase(turn), matter);

    private static string Phrase(GuessTurn turn) => turn switch
    {
        GuessTurn.Quarter => "Every quarter",
        GuessTurn.HalfYear => "Every half year",
        GuessTurn.Year => "Every year",
        _ => "Every longer",
    };
}
