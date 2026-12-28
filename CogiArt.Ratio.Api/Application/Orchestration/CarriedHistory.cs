// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What a continued run takes over from an earlier one. <paramref name="Messages"/> is the model history to start with, oldest first;
/// <paramref name="Cut"/> is true when something of the earlier history is really missing in it.
/// </summary>
public sealed record CarriedHistory(List<LLMMessage> Messages, bool Cut);
