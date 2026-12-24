// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Memory;

/// <summary>
/// The result of the start check (singleton): the state and, when the extension is enabled, its version.
/// </summary>
public sealed class MemoryVectorStatus
{
    public MemoryVectorState State { get; private set; }

    public string? ExtensionVersion { get; private set; }

    public void Set(MemoryVectorState state, string? extensionVersion)
    {
        State = state;
        ExtensionVersion = extensionVersion;
    }
}
