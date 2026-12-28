// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;

namespace CogiArt.Ratio.Api.Infrastructure.Embedding;

/// <summary>
/// Gives memory that native code has freed back to the system. On Linux the C library otherwise keeps much of what a released
/// model held, and each load adds to it; elsewhere nothing is done.
/// </summary>
internal static class NativeHeap
{
    private const string CLibrary = "libc";

    internal static void Trim()
    {
        if (OperatingSystem.IsLinux())
        {
            TrimAll(0);
        }
    }

    [DllImport(CLibrary, EntryPoint = "malloc_trim")]
    private static extern int TrimAll(nuint keptBytes);
}
