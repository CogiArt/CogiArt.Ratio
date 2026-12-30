// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// When the owner is asked whether a change of a draft holds from now on: after <see cref="UnansweredInARow"/> questions in a row that made
/// no rule only one in <see cref="QuietDays"/> days. And from how many drafts of a month on their number is shown.
/// </summary>
public static class DraftStepLimits
{
    public const int UnansweredInARow = 3;
    public const int QuietDays = 7;
    /// <summary>What the owner's words leave free in a rule for the kind of text the page writes in front, in every language.</summary>
    public const int TemplatePrefixMaxChars = 20;
    public const int WordsMaxChars = MemoryLimits.ItemMaxChars - TemplatePrefixMaxChars;
    public const int MonthMinDrafts = 5;
    public const int MonthsShown = 2;
    public const int EnumMaxLength = 20;
}
