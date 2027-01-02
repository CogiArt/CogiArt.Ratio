// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>The page a run asks the screen to show, by the names of the library's one list.</summary>
/// <param name="Role">The app's role</param>
/// <param name="Page">The page's name</param>
/// <param name="Jump">True when the screen may go there by itself; else it only offers a button</param>
public sealed record PageWishView(string Role, string Page, bool Jump);
