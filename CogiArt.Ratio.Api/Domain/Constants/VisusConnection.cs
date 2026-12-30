// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// What a setup may connect Ratio to beside Dictor and Auditus: Visus, under the key it has on a server, and the tools the setup
/// accepts. The weather and the warnings take no input and run without asking after the yes; the search is set to ask, so each search waits for the
/// owner's click. The question in <c>deploy/app.conf</c> says all of it. Any other tool of Visus stays off until the owner accepts it.
/// </summary>
public static class VisusConnection
{
    public const string App = "visus";
    public const string GetWeather = "get_weather";
    public const string SearchWeb = "search_web";
    public const string GetWarnings = "get_warnings";
    public const string StatusKey = "status";
    public const string StatusReady = "ready";

    public static readonly string[] Tools = [GetWeather, SearchWeb, GetWarnings];
    public static readonly string[] ReadingTools = [GetWeather, GetWarnings];
}
