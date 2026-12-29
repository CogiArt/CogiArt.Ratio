// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>How a call for a search sentence ended; only this kind and the duration are logged.</summary>
public enum MemorySearchSentenceOutcome
{
    Made,
    Discarded,
    Failed,
    TimedOut,
}
