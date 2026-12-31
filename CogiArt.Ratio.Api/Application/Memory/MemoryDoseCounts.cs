// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>How many proposals were handed out in a state of their conversation and how many of them the owner kept.</summary>
/// <param name="Dose">The state</param>
/// <param name="Min">The lowest number of proposals of a conversation in that state</param>
/// <param name="Max">The highest such number, null when the state has no upper border</param>
/// <param name="Proposed">The proposals handed out in that state (a direct command's accepted one left out)</param>
/// <param name="Kept">Those of them accepted or changed</param>
/// <param name="Rejected">Those of them rejected</param>
/// <param name="Expired">Those of them expired</param>
public sealed record MemoryDoseCounts(MemoryDose Dose, int Min, int? Max, int Proposed, int Kept, int Rejected, int Expired);
