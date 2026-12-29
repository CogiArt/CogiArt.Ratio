// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// The periods and caps of the list "Still open". <see cref="MinReadIntervalSeconds"/> also protects waiting confirmation cards: every
/// read takes two runs of the library, which holds 32 per owner and drops the oldest. Reads two minutes apart alone never push out a run
/// within the 30 minutes it lives.
/// Auditus cuts an answer at 12 000 characters, and a cut answer cannot be read; <see cref="NotesPerList"/> are the lengths of the list
/// Ratio asks for one after the other until one comes back whole.
/// </summary>
public static class OpenItemLimits
{
    public const int MinReadIntervalSeconds = 120;
    public const int ReadTimeoutSeconds = 20;
    public const int UntouchedDays = 30;
    public const int AfterDueDays = 14;
    public const int EndedShownDays = 30;
    public const int DictorOrders = 50;
    public const int NotesReadSingly = 10;
    public const int RequestMinImportance = 4;
    public const int NotesReceivedWithinDays = 92;
    public const int TextMaxChars = 200;
    public static readonly IReadOnlyList<int> NotesPerList = [10, 5, 2, 1];
}
