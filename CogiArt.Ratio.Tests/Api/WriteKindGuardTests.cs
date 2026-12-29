// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Presentation.Constants;
using CogiArt.Ratio.Api.Presentation.Hosting;
using CogiArt.Ratio.Tests.Architecture;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// Every writing route states its kind (<see cref="KcWriteKind"/>), and every place that can answer outside the routes is on the list
/// below, each looked at once: the session cookie step only renames a cookie on reads, the UI steps answer 404 for an unusual API path
/// and serve files, the headers and the request guard only add or refuse, and the Run of the embedding session is the computation of
/// ONNX Runtime, not a pipeline step (the search matches the call by name). A new route or place fails here. The host has a UI folder, so
/// the fallback to the index page is part of the check.
/// </summary>
[TestFixture]
public class WriteKindGuardTests
{
    private const string FrameOrigin = "https://apps.example.org";

    private static readonly string[] PipelineSteps =
    [
        "Infrastructure/Embedding/OnnxEmbeddingSession.cs: Run",
        "Presentation/Hosting/EarlierSessionCookie.cs: Use",
        "Presentation/Hosting/UiHostingSetup.cs: Run",
        "Presentation/Hosting/UiHostingSetup.cs: UseWhen",
        "Presentation/Hosting/UiHostingSetup.cs: UseWhen",
        "Program.cs: UseMiddleware<RequestGuardMiddleware>",
        "Program.cs: UseMiddleware<SecurityHeadersMiddleware>",
    ];

    [Test]
    public async Task Every_writing_route_states_its_kind()
    {
        await TestDatabase.ResetAsync();
        var uiRoot = Path.Combine(Path.GetTempPath(), $"ratio-kinds-ui-{Guid.NewGuid():N}");
        Directory.CreateDirectory(uiRoot);
        await File.WriteAllTextAsync(Path.Combine(uiRoot, UiHosting.IndexFile), "<html></html>");
        using var factory = new RatioApiFactory(new Dictionary<string, string?> { [UiHosting.RootPathKey] = uiRoot });

        KcWriteKinds.Unclassified(factory.Services.GetRequiredService<EndpointDataSource>().Endpoints).ShouldBeEmpty();
    }

    [Test]
    public async Task The_fallback_for_unknown_api_paths_takes_every_method_and_is_part_of_the_check()
    {
        await TestDatabase.ResetAsync();
        using var factory = new RatioApiFactory();
        var fallback = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Single(endpoint => endpoint.RoutePattern.RawText == ApiPaths.FallbackPattern);
        var withoutKind = new RouteEndpoint(
            fallback.RequestDelegate!, fallback.RoutePattern, fallback.Order,
            new EndpointMetadataCollection(fallback.Metadata.Where(entry => entry is not KcWriteAttribute)), fallback.DisplayName);

        fallback.Metadata.GetMetadata<IHttpMethodMetadata>().ShouldBeNull();
        fallback.Metadata.GetMetadata<KcWriteAttribute>().ShouldNotBeNull().Kind.ShouldBe(KcWriteKind.Ordinary);
        KcWriteKinds.Unclassified([withoutKind]).ShouldHaveSingleItem().ShouldContain(ApiPaths.FallbackPattern);
    }

    [Test]
    public void Every_step_outside_the_routes_is_known() =>
        KcPipelineSteps.In(RepositoryPaths.ApiRoot()).ShouldBe(PipelineSteps);

    [Test]
    public async Task The_origins_of_a_shared_page_come_from_the_configuration_and_are_none_by_default()
    {
        await TestDatabase.ResetAsync();
        using var plain = new RatioApiFactory();
        using var shared = new RatioApiFactory(
            new Dictionary<string, string?> { [RatioHostingSettings.FrameOriginsKey + ":0"] = $" {FrameOrigin} " });

        OriginsOf(plain).ShouldBeEmpty();
        OriginsOf(shared).ShouldBe([FrameOrigin]);
    }

    private static IReadOnlyList<string> OriginsOf(RatioApiFactory factory) =>
        factory.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.Hosting.FrameOrigins;
}
