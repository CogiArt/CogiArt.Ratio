// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>The last reading as the memory page tells it.</summary>
public sealed record LastReadingView(DateTime StartedUtc, ReadingOutcome Outcome, int Messages, int LeftOutByLimit, int Named, int Stored);
