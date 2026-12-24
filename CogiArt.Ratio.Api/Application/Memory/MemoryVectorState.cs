// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Whether the vector tables can be used, as found at start: the extension is not on the PostgreSQL server, it is there but not
/// enabled for Ratio's database, or the vector migration failed. Everything but <see cref="Ready"/> means keywords only.
/// </summary>
public enum MemoryVectorState
{
    NotChecked,
    Ready,
    ExtensionNotInstalled,
    ExtensionNotEnabled,
    MigrationFailed,
}
