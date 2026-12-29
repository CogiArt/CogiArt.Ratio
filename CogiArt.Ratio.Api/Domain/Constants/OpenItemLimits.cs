// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// The periods and caps of the list "Still open". <see cref="MinReadIntervalSeconds"/> also protects waiting confirmation cards: every
/// read takes one run of the library, which holds 32 per owner and drops the oldest, so reads must stay rare beside the ten minutes a card waits.
/// </summary>
public static class OpenItemLimits
{
    public const int MinReadIntervalSeconds = 60;
    public const int ReadTimeoutSeconds = 20;
    public const int UntouchedDays = 30;
    public const int AfterDueDays = 14;
    public const int EndedShownDays = 30;
    public const int DictorOrders = 50;
    public const int NotesPerList = 20;
    public const int NotesReadSingly = 20;
    public const int RequestMinImportance = 4;
    public const int NotesReceivedWithinDays = 92;
    public const int TextMaxChars = 200;
}
