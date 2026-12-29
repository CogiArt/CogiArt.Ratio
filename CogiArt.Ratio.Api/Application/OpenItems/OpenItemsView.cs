// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.OpenItems;


/// <summary>
/// The list "Still open".
/// </summary>
/// <param name="Open">The lines followed now, those with a deadline first</param>
/// <param name="Ended">The lines that ended in the last days, the newest first</param>
/// <param name="Sources">How each app was read</param>
/// <param name="Names">The names behind the placeholders of Auditus' lines; null when it gave none</param>
/// <param name="FinishedCount">How many of the ended lines are finished, by the app's word or the owner's click</param>
/// <param name="FinishedByOwnerCount">How many of those Ratio still held for open when the owner clicked</param>
/// <param name="ShownDays">For how many days an ended line is shown and counted</param>
public sealed record OpenItemsView(
    IReadOnlyList<OpenItemView> Open, IReadOnlyList<OpenItemView> Ended, IReadOnlyList<OpenItemSourceView> Sources,
    IReadOnlyDictionary<string, string>? Names, int FinishedCount, int FinishedByOwnerCount, int ShownDays);
