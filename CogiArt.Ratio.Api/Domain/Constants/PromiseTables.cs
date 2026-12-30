// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>The names of the tables of the promises, their indexes and checks.</summary>
public static class PromiseTables
{
    public const string Promises = "promises";
    public const string Messages = "promise_messages";
    public const string Switches = "promise_switches";
    public const string PromisesOwnerIndex = "ix_promises_owner_id_end";
    public const string PromisesRunIndex = "ix_promises_run_id";
    public const string OpenHasMatterCheck = "ck_promises_open_has_matter";
    public const string OpenIsHeldCheck = "ck_promises_open_has_run_or_kept";
    public const string BareWithoutMatterCheck = "ck_promises_without_matter_is_bare";
    public const string QuotePlaceCheck = "ck_promises_quote_place";
    public const string EndedCheck = "ck_promises_end_and_time";
    public const string NoPromiseCheck = "ck_promises_no_promise_without_matter";
}
