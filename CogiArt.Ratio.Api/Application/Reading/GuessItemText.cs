// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// The text of the item the owner's yes makes: like <see cref="GuessSentence"/>, but a longer turn reads <c>Every few years</c>, and a
/// chosen month is added, named by the invariant culture, so no language list is needed.
/// </summary>
public static class GuessItemText
{
    private const string LongerPhrase = "Every few years: {0}";
    private const string MonthSuffix = ", in {0}";

    /// <param name="turn">The turn of the matter</param>
    /// <param name="matter">The matter</param>
    /// <param name="month">1 to 12, or null</param>
    public static string Of(GuessTurn turn, string matter, int? month = null)
    {
        var text = turn == GuessTurn.Longer
            ? string.Format(CultureInfo.InvariantCulture, LongerPhrase, matter)
            : GuessSentence.Of(turn, matter);
        return month is { } chosen
            ? text + string.Format(CultureInfo.InvariantCulture, MonthSuffix, CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(chosen))
            : text;
    }
}
