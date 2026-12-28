// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Memory;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>One sentence of the owner that the memory pass assigned to a field of «About me».</summary>
public sealed record OwnerFactQuote(AboutOwnerField Field, string Quote);
