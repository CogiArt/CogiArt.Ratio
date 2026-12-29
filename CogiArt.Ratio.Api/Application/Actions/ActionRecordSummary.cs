// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>What the owner sees of the record: how many calls it holds and how long a call stays.</summary>
public sealed record ActionRecordSummary(int Count, int KeptDays);
