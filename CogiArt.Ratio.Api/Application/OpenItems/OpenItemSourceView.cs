// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.OpenItems;

namespace CogiArt.Ratio.Api.Application.OpenItems;


/// <summary>How an app was read.</summary>
/// <param name="Source">The app</param>
/// <param name="State">How the last read ended</param>
/// <param name="ReadUtc">When its entries were last read, or null</param>
/// <param name="HasMore">Whether it has more entries than it listed</param>
public sealed record OpenItemSourceView(OpenItemSource Source, OpenItemReadState State, DateTime? ReadUtc, bool HasMore);
