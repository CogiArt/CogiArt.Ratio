// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>A stored message as a version without the heard mark reads it.</summary>
internal sealed record OldShapeRunMessage(RunMessageRole Role, string Text, IReadOnlyList<OldShapeMessageSegment> Segments);
