// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>How many guesses are shown, wait for their turn and are remembered as declined.</summary>
public sealed record GuessCountsView(int Shown, int Waiting, int Declined);
