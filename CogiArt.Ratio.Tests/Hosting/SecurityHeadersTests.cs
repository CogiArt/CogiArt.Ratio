// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Presentation.Constants;
using CogiArt.Ratio.Tests.Api;
using CogiArt.Ratio.Tests.Integration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Hosting;

/// <summary>
/// The permissions policy of an API answer lets Ratio's own page use the microphone (the speech area is on for the shared bar) and
/// keeps the camera and the location off.
/// </summary>
[TestFixture]
public class SecurityHeadersTests
{
    private const string SessionPath = "/api/session";
    private const string MicrophoneForSelf = "microphone=(self)";
    private const string CameraOff = "camera=()";
    private const string GeolocationOff = "geolocation=()";

    [OneTimeSetUp]
    public Task OneTimeSetUp() => TestDatabase.ResetAsync();

    [Test]
    public async Task An_api_answer_allows_the_microphone_for_self_and_nothing_else()
    {
        using var factory = new RatioApiFactory();
        using var client = factory.CreateClient();

        var response = await client.GetAsync(SessionPath);

        response.Headers.GetValues(SecurityHeaderValues.PermissionsPolicyHeaderName).Single()
            .ShouldBe($"{MicrophoneForSelf}, {CameraOff}, {GeolocationOff}");
    }
}
