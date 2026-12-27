// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// What a setup may connect Ratio to beside Dictor and Auditus: Visus, under the key it has on a server, and the one tool the setup
/// accepts (read from <c>CogiArt.Visus.Api/Presentation/Mcp/WeatherToolTexts</c>). It takes no input and runs without asking after the
/// yes, which the question in <c>deploy/app.conf</c> says. Any other tool of Visus stays off until the owner accepts it.
/// </summary>
public static class VisusConnection
{
    public const string App = "visus";
    public const string GetWeather = "get_weather";
    public const string StatusKey = "status";
    public const string StatusReady = "ready";

    public static readonly string[] Tools = [GetWeather];
}
