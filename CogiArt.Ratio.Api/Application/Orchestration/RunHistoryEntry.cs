// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>One message of the model history rebuilt from a stored conversation.</summary>
public sealed record RunHistoryEntry(string Role, string Content);
