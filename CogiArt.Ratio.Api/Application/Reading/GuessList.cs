// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>The shown guesses that wait for the owner, oldest first.</summary>
public sealed record GuessList(IReadOnlyList<GuessView> Guesses);
