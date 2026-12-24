// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

namespace CogiArt.Ratio.Api.Domain.Constants;

/// <summary>
/// Where Dictor serves what (read from <c>CogiArt.Dictor</c> at <c>d28a0a3</c>): its MCP server and its web app share one origin without
/// a path base, the MCP route is the library's default and the page of one order is <c>/orders/{id}</c>.
/// </summary>
public static class DictorWeb
{
    public const string McpPath = "/mcp";
    public const string OrderPath = "/orders/";
}
