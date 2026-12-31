// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.OpenItems;

namespace CogiArt.Ratio.Api.Application.OpenItems;

/// <summary>
/// One line of the page. Title and detail are the app's text, shown as plain text; both are null when the app did not give them this time.
/// </summary>
/// <param name="Id">The line</param>
/// <param name="Source">The app</param>
/// <param name="Kind">What is open; null when the app did not list the entry this time</param>
/// <param name="Title">The subject or title</param>
/// <param name="Detail">What is expected</param>
/// <param name="CreatedUtc">When it was created or received</param>
/// <param name="DueOn">The deadline</param>
/// <param name="Link">The entry's page in the web app of Dictor or Auditus</param>
/// <param name="End">Why it is no longer followed; null for an open line</param>
/// <param name="EndedUtc">Since when</param>
public sealed record OpenItemView(
    Guid Id, OpenItemSource Source, OpenItemKind? Kind, string? Title, string? Detail, DateTime CreatedUtc, DateOnly? DueOn, string? Link,
    OpenItemEnd? End, DateTime? EndedUtc);
