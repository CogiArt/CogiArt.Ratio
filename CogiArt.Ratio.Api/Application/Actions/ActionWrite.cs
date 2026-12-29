// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>One row to store.</summary>
/// <param name="Entry">The held call</param>
/// <param name="Call">A copy of its row as it was when taken</param>
/// <param name="Revision">The revision of that copy</param>
/// <param name="Insert">True while the row is not stored at all</param>
public sealed record ActionWrite(ActionEntry Entry, ActionCall Call, int Revision, bool Insert);
