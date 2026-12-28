// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>One result of a search as the owner gets it below the answer. The title is foreign text.</summary>
/// <param name="Title">The page's title, one capped line</param>
/// <param name="Address">An absolute http or https address</param>
public sealed record SearchSource(string Title, string Address);
