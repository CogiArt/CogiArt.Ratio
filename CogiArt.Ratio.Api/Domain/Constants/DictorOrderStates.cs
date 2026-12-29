// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// The states of an order and of its latest draft as Dictor's <c>list_drafts</c> names them (read from <c>CogiArt.Dictor.Api/Domain/Enums</c>
/// at <c>46eddcd</c>), and the arguments that ask for all orders.
/// </summary>
public static class DictorOrderStates
{
    public const string StateKey = "state";
    public const string SubjectKey = "subject";
    public const string LimitArgument = "limit";
    public const string AllValue = "all";

    public const string OrderOpen = "Open";
    public const string OrderReleased = "Released";
    public const string OrderAwaitingAnswer = "AwaitingAnswer";
    public const string DraftAwaitingRelease = "AwaitingRelease";
    public const string DraftReleased = "Released";
    public const string DraftDiscarded = "Discarded";
}
