// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Common.Api.Auth;
using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Presentation.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// Every ordinary writing route stands in one of two lists: the common surface passes it on to Ratio, or it does not on purpose
/// (deleting the record of actions, and the settings and connections, which belong to the page that keeps them). The common surface
/// has a fixed list of its own (AGENTS.md, "App frame"), which this repository cannot read. So a new or renamed route fails here until
/// it is put into one of the lists; one in <see cref="PassedOn"/> also has to be added there, and that surface is installed before
/// Ratio. A route marked for the own page or for programs is not asked about, nor one that only another configuration maps.
/// </summary>
[TestFixture]
public partial class FrameWriteRouteGuardTests
{
    private const string IdPlaceholder = "{id}";

    private static readonly string[] PassedOn =
    [
        "DELETE /api/conversations/{id}",
        "DELETE /api/memory/candidates/{id}",
        "DELETE /api/memory/habits",
        "DELETE /api/memory/items/{id}",
        "DELETE /api/memory/long-turns/guesses",
        "DELETE /api/speech/glossary/{id}",
        "POST /api/app-link/sign-in/finish",
        "POST /api/app-link/sign-in/start",
        "POST /api/connections/tools/{id}/switch-off",
        "POST /api/connections/{id}/switch-off",
        "POST /api/conversations/{id}/about-me",
        "POST /api/mcp-client/connections/{id}/test",
        "POST /api/mcp-client/connections/{id}/tools/refresh",
        "POST /api/memory/candidates/{id}/decision",
        "POST /api/memory/corrections/{id}",
        "POST /api/memory/habits/off",
        "POST /api/memory/habits/on",
        "POST /api/memory/habits/{id}/no",
        "POST /api/memory/habits/{id}/yes",
        "POST /api/memory/items/{id}/withdraw",
        "POST /api/memory/long-turns/guesses/{id}/no",
        "POST /api/memory/long-turns/guesses/{id}/yes",
        "POST /api/memory/long-turns/off",
        "POST /api/memory/long-turns/on",
        "POST /api/open-items/{id}/decision",
        "POST /api/promises/off",
        "POST /api/promises/offer",
        "POST /api/promises/offers/off",
        "POST /api/promises/offers/on",
        "POST /api/promises/on",
        "POST /api/promises/{id}/decision",
        "POST /api/promises/{id}/offer",
        "POST /api/runs",
        "POST /api/runs/current/close",
        "POST /api/runs/{id}/cancel",
        "POST /api/runs/{id}/confirmations/{id}",
        "POST /api/session/logout",
        "POST /api/speech/glossary",
        "POST /api/speech/synthesize",
        "POST /api/speech/transcribe",
        "PUT /api/memory/items/{id}",
        "PUT /api/preferences/language",
        "PUT /api/preferences/theme",
        "PUT /api/speech/glossary/{id}",
        "PUT /api/speech/voice/spoken-replies",
    ];

    private static readonly string[] NotPassedOn =
    [
        "DELETE /api/llm/models/{modelId}",
        "DELETE /api/memory/record",
        "DELETE /api/speech/settings/cloud-consent",
        "POST /api/app-link/sign-in/fresh/start",
        "POST /api/app-link/source/default",
        "POST /api/app-link/source/refresh",
        "POST /api/llm/models",
        "POST /api/llm/models/sync",
        "POST /api/llm/providers/discover",
        "POST /api/llm/providers/{providerId}/models/sync",
        "POST /api/session/events",
        "PUT /api/llm/models/{modelId}/default",
        "PUT /api/llm/models/{modelId}/enabled",
        "PUT /api/llm/providers/{providerId}",
        "PUT /api/llm/tasks/{taskKey}",
        "PUT /api/mcp-client/connections/{id}",
        "PUT /api/mcp-client/tools/{id}/policy",
        "PUT /api/speech/settings",
    ];

    [Test]
    public async Task Every_ordinary_writing_route_is_passed_on_or_left_out_on_purpose()
    {
        await TestDatabase.ResetAsync();
        using var factory = new RatioApiFactory();

        var routes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .Where(IsOrdinary)
            .Select(endpoint => Plain(KcRecoveryRestriction.RouteKey(endpoint)))
            .Distinct(StringComparer.Ordinal)
            .Order(StringComparer.Ordinal);

        routes.ShouldBe(
            PassedOn.Concat(NotPassedOn).Order(StringComparer.Ordinal),
            "Put a new writing route into one of the two lists; one that is passed on is added to the common surface first.");
    }

    [Test]
    public void The_scan_finds_a_new_ordinary_route_and_leaves_an_unmarked_one()
    {
        var added = Sample(new HttpMethodMetadata(["POST"]), new KcWriteAttribute(KcWriteKind.Ordinary));

        IsOrdinary(added).ShouldBeTrue();
        Plain(KcRecoveryRestriction.RouteKey(added)).ShouldBe("POST /api/sample/{id}/on");
        IsOrdinary(Sample(new HttpMethodMetadata(["GET"]))).ShouldBeFalse();
    }

    private static RouteEndpoint Sample(params object[] metadata) =>
        new(_ => Task.CompletedTask, RoutePatternFactory.Parse("api/sample/{sampleId:guid}/on"), 0, new EndpointMetadataCollection(metadata), null);

    private static bool IsOrdinary(Endpoint endpoint) =>
        endpoint.Metadata.GetOrderedMetadata<KcWriteAttribute>() is { Count: > 0 } marks
        && marks.All(mark => mark.Kind == KcWriteKind.Ordinary)
        && endpoint is not RouteEndpoint { RoutePattern.RawText: ApiPaths.FallbackPattern };

    /// <summary>The route as the common surface writes it: a slash before the path and every id as <c>{id}</c>.</summary>
    private static string Plain(string key) => IdParameter().Replace(key.Replace(" /", " ").Replace(" ", " /"), IdPlaceholder);

    [GeneratedRegex(@"\{[A-Za-z]+:guid\}", RegexOptions.CultureInvariant)]
    private static partial Regex IdParameter();
}
