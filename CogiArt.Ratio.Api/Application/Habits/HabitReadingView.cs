// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>The numbers of the last reading that sent something.</summary>
/// <param name="StartedUtc">Its start</param>
/// <param name="Completed">False when it is still at work or did not come to its end</param>
/// <param name="Messages">Messages it sent</param>
/// <param name="LeftOut">Older messages it had no room for</param>
/// <param name="Named">Habits it named</param>
/// <param name="NotKept">Those among them that were not kept</param>
public sealed record HabitReadingView(DateTime StartedUtc, bool Completed, int Messages, int LeftOut, int Named, int NotKept);
