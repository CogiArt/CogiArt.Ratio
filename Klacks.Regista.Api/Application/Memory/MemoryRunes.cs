// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Application.Memory;

/// <summary>
/// Counts the characters of a text as Unicode scalar values (runes), so a character outside the Basic Multilingual Plane counts once
/// and not as two UTF-16 units.
/// </summary>
public static class MemoryRunes
{
    /// <param name="text">Any text</param>
    public static int Count(string text) => text.EnumerateRunes().Count();
}
