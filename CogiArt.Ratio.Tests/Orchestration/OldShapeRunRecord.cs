// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>The segments of a stored run as a version without the heard mark reads them.</summary>
internal sealed record OldShapeRunRecord(IReadOnlyList<OldShapeRunMessage> Messages, IReadOnlyList<OldShapeMessageSegment> OwnerSegments);
