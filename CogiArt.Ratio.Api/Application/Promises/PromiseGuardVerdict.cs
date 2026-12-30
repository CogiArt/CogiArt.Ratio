// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Promises;

/// <summary>What the guard's answer says about one line; only <c>Free</c> lets it be kept.</summary>
public enum PromiseGuardVerdict
{
    Unclear,
    Subject,
    Free,
}
