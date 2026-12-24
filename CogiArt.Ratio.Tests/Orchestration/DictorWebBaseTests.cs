// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Application.Orchestration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// Dictor's web address is the origin of the stored MCP address, and only when that address is Dictor's fixed MCP route on http or https.
/// </summary>
[TestFixture]
public class DictorWebBaseTests
{
    [TestCase("http://127.0.0.1:5090/mcp", "http://127.0.0.1:5090")]
    [TestCase("http://localhost/mcp", "http://localhost")]
    [TestCase("https://localhost:5443/mcp", "https://localhost:5443")]
    [TestCase("http://[::1]:5090/mcp", "http://[::1]:5090")]
    public void The_origin_of_the_MCP_route_is_the_web_base(string address, string expected)
    {
        DictorWebBase.Of(address).ShouldBe(expected);
    }

    [TestCase("http://127.0.0.1:5090")]
    [TestCase("http://127.0.0.1:5090/mcp/")]
    [TestCase("http://127.0.0.1:5090/dictor/mcp")]
    [TestCase("http://127.0.0.1:5090/MCP")]
    [TestCase("http://127.0.0.1:5090/mcp?x=1")]
    [TestCase("http://127.0.0.1:5090/mcp#x")]
    [TestCase("http://user@127.0.0.1:5090/mcp")]
    [TestCase("ftp://127.0.0.1/mcp")]
    [TestCase("file:///mcp")]
    [TestCase("/mcp")]
    [TestCase("")]
    public void Any_other_address_has_no_web_base(string address)
    {
        DictorWebBase.Of(address).ShouldBeNull();
    }
}
