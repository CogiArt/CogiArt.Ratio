// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>The contract of the search of Visus: its one argument, the longest words it takes, and the names in its answer.</summary>
public static class SearchProtocol
{
    public const string QueryArgument = "query";
    public const int MaxQueryChars = 150;
    public const string ResultsKey = "results";
    public const string TitleKey = "title";
    public const string AddressKey = "address";
    public const string CodeKey = "code";
    public const int MaxSources = 5;
    public const int MaxTitleChars = 200;
}
