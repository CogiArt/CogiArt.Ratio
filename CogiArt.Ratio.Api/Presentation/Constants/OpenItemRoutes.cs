// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Constants;

/// <summary>The owner's routes of the list "Still open".</summary>
public static class OpenItemRoutes
{
    public const string List = "api/open-items";
    public const string Decision = "api/open-items/{itemId:guid}/decision";
    public const string NotAllowedTitle = "This line cannot be changed in its present state.";
}
