// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace Klacks.Regista.Api.Domain.Constants;

/// <summary>
/// The apps Regista is made to work with. A connection counts as one of them when its key or its name contains the app's name (any
/// letter case); an app without such a connection is reported as not connected, so the assistant can say so plainly.
/// </summary>
public static class RegistaKnownApps
{
    public const string Pennino = "Pennino";
    public const string Distill = "Distill";

    public static readonly string[] All = [Pennino, Distill];
}
