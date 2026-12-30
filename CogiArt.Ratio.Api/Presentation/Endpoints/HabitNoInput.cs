// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Habits;

namespace CogiArt.Ratio.Api.Presentation.Endpoints;

/// <summary>The body of the owner's no to a supposed habit.</summary>
/// <param name="Reason">Why; without one the body is not valid</param>
public sealed record HabitNoInput(HabitRefusal? Reason);
