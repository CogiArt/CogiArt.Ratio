// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>One line the finder named, before the guard is asked about it.</summary>
/// <param name="Quote">The part of the message that shows it, whitespace collapsed</param>
/// <param name="Matter">The matter on one line, cut to its first words</param>
/// <param name="DueOn">The day it is due, or null</param>
public sealed record PromiseLine(string Quote, string Matter, DateOnly? DueOn);
