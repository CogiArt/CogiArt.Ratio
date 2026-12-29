// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Reading;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>One matter the first call named.</summary>
/// <param name="Message">The index of the message within that call, from 0</param>
/// <param name="Matter">The matter on one line</param>
/// <param name="Turn">Its turn</param>
public sealed record LongTurnMatter(int Message, string Matter, GuessTurn Turn);
