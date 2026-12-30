// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>The official words of one warning in one language, exactly as received.</summary>
/// <param name="Event">The source's name of the event</param>
/// <param name="Description">The source's description, may be empty</param>
public sealed record OfficialWarningText(string Event, string Description);
