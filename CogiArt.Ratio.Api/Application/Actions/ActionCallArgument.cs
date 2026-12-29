// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Actions;

/// <summary>One argument of an attempted call: its name from the accepted input schema and where its value was found, never the value.</summary>
public sealed record ActionCallArgument
{
    public Guid CallId { get; set; }

    public int OwnerId { get; set; }

    public int Position { get; set; }

    public string Name { get; set; } = string.Empty;

    public ActionOrigins Origin { get; set; }

    public bool Compared { get; set; }
}
