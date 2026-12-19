// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Orchestration;

/// <summary>
/// The memory part of a run: no pass yet (still working), the pass runs, the pass is done, nothing was noted (the
/// pass failed, timed out or was discarded, or the run stopped and got no pass), or the memory was not available at run start (no items applied, nothing noted).
/// </summary>
public enum RunMemoryState
{
    None = 0,
    Pending = 1,
    Done = 2,
    NotNoted = 3,
    Unavailable = 4,
}
