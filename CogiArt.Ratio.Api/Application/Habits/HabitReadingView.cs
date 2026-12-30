// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Habits;

/// <summary>The numbers of the last reading that sent something.</summary>
/// <param name="StartedUtc">Its start</param>
/// <param name="Completed">False while it is at work and when it did not come to its end</param>
/// <param name="Running">Whether it is at work now; neither this nor completed means it failed or was ended</param>
/// <param name="Messages">Messages it sent</param>
/// <param name="LeftOut">Older messages it had no room for</param>
/// <param name="Named">Habits it named</param>
/// <param name="NotKept">Those among them that were not kept</param>
public sealed record HabitReadingView(DateTime StartedUtc, bool Completed, bool Running, int Messages, int LeftOut, int Named, int NotKept);
