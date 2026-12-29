// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>One result of a search as the owner gets it below the answer. The title is foreign text.</summary>
/// <param name="Title">The page's title, one capped line</param>
/// <param name="Address">An absolute http or https address</param>
/// <param name="Host">The host of the address in its ASCII form, shown beside the title so a title cannot pass for another site</param>
public sealed record SearchSource(string Title, string Address, string Host);
