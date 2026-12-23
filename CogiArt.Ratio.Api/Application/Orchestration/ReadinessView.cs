// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>
/// What is missing before the owner's next request.
/// </summary>
/// <param name="Notices">The missing apps, connections or model; empty when nothing is missing</param>
public sealed record ReadinessView(IReadOnlyList<ConnectionNotice> Notices);
