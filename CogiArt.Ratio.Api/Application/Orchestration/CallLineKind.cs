// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What one line of the conversation says about a call to another app: Ratio looked there; the app did not answer, may not be used,
/// answered with an error, was not asked, holds an answer Ratio may not read, or is still working; no connected app offers what was
/// asked for; a write failed; Ratio looked there but may not read some entries of the list; the app of a write does not answer (nothing ran); or
/// Ratio read the weather there, whose source has to be named; or a tool was not called because it would have to be set to ask; or how a reading of the official warnings ended. The UI owns the sentence of each kind.
/// </summary>
public enum CallLineKind
{
    Looked = 0,
    NoAnswer = 1,
    NoAccess = 2,
    AnswerError = 3,
    NotAsked = 4,
    Withheld = 5,
    StillWorking = 6,
    NoSuchTool = 7,
    WriteFailed = 8,
    PartlyWithheld = 9,
    NotReached = 10,
    WeatherLooked = 11,
    NeedsAsk = 12,
    SearchFound = 13,
    SearchEmpty = 14,
    SearchDailyLimit = 15,
    SearchNoKey = 16,
    SearchKeyRefused = 17,
    SearchServiceLimit = 18,
    SearchUnavailable = 19,
    SearchInvalid = 20,
    WarningsFound = 21,
    WarningsNone = 22,
    WarningsFailed = 23,
    WarningsLoading = 24,
    WarningsNoPlace = 25,
}
