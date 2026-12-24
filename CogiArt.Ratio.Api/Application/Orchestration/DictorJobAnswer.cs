// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Application.Orchestration;

/// <summary>What an answer of a Dictor job tool says about its job.</summary>
public enum DictorJobAnswer
{
    /// <summary>Nothing Ratio can read; the job's end is not known.</summary>
    Unreadable = 0,
    Working = 1,
    Done = 2,

    /// <summary>Done, but the answer is cut: its text has to be read in the app.</summary>
    DoneCut = 3,

    /// <summary>Failed, nothing stored: no model is usable.</summary>
    NoModel = 4,

    /// <summary>Failed, nothing stored: the model call failed.</summary>
    ModelFailed = 5,

    /// <summary>Failed, nothing stored: the draft changed meanwhile.</summary>
    RoundConflict = 6,

    /// <summary>Dictor's general failure: whether something was stored is not known.</summary>
    Failed = 7,

    /// <summary>Not done, nothing stored: the order or draft does not exist.</summary>
    NotFound = 8,

    /// <summary>Not done, nothing stored: the order is released.</summary>
    OrderReleased = 9,

    /// <summary>Not done, nothing stored: the order was not created through this connection.</summary>
    ForeignOrder = 10,

    /// <summary>Not done, nothing stored: the draft holds values the owner typed in.</summary>
    InsertedValues = 11,

    /// <summary>Not done, nothing stored: the text was empty.</summary>
    EmptyText = 12,
}
