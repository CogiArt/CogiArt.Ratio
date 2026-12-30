// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>A message segment as a version without the heard mark reads it.</summary>
internal sealed record OldShapeMessageSegment(MessageSegmentKind Kind, string Text);
