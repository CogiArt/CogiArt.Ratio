// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>One official severe-weather warning as Visus answered it; for the owner alone, never for a model.</summary>
/// <param name="SentUtc">When the source issued it</param>
/// <param name="OnsetUtc">From when it holds</param>
/// <param name="ExpiresUtc">Until when it holds</param>
/// <param name="Possible">True when the source rates it as possible</param>
/// <param name="Level">The level on the source's scale, or null</param>
/// <param name="Colour">The source's word for the level, or null</param>
/// <param name="Region">The area, or null</param>
/// <param name="AltitudeM">From which height, or null</param>
/// <param name="CeilingM">Up to which height, or null</param>
/// <param name="Texts">The official words by language</param>
public sealed record OfficialWarning(
    DateTimeOffset SentUtc, DateTimeOffset OnsetUtc, DateTimeOffset ExpiresUtc, bool Possible, int? Level, string? Colour, string? Region,
    double? AltitudeM, double? CeilingM, IReadOnlyDictionary<string, OfficialWarningText> Texts);
