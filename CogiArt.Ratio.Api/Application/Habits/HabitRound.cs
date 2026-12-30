// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>What stays fixed during one reading.</summary>
/// <param name="OwnerId">The owner</param>
/// <param name="SinceUtc">The beginning of the switch the reading started under</param>
/// <param name="StartedUtc">Its start</param>
/// <param name="First">The model it started with</param>
public sealed record HabitRound(int OwnerId, DateTime SinceUtc, DateTime StartedUtc, ConfiguredLlm First);
