// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Presentation.Constants;

/// <summary>The owner's routes that only switch a connection to another app, or one of its tools, off.</summary>
public static class ConnectionSwitchRoutes
{
    public const string ConnectionOff = "api/connections/{connectionId:guid}/switch-off";
    public const string ToolOff = "api/connections/tools/{toolId:guid}/switch-off";
}
