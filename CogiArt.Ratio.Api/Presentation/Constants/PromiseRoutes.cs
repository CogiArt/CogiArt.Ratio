// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Constants;

/// <summary>The owner's routes of the promises.</summary>
public static class PromiseRoutes
{
    public const string State = "api/promises";
    public const string On = "api/promises/on";
    public const string Off = "api/promises/off";
    public const string Decision = "api/promises/{promiseId:guid}/decision";
}
