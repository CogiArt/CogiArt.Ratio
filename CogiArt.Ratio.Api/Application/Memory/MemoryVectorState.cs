// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// Whether the vector tables can be used, as found at start: the extension is not on the PostgreSQL server, it is there but not
/// enabled for Ratio's database, the vector migration failed, or it is recorded as applied but the table is gone. Everything but <see cref="Ready"/> means keywords only.
/// </summary>
public enum MemoryVectorState
{
    NotChecked,
    Ready,
    ExtensionNotInstalled,
    ExtensionNotEnabled,
    MigrationFailed,
    TableMissing,
}
