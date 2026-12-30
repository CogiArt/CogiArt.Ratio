// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Promises;

/// <summary>The owner's click on a line.</summary>
public enum PromiseDecision
{
    Done,
    NotNeeded,
    NoPromise,
    Keep,
    Undo,
}
