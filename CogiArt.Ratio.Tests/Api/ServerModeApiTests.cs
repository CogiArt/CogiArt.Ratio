// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Net;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text.Json;
using CogiArt.Common.Api.Auth.Maintenance;
using CogiArt.Common.Api.Core;
using CogiArt.Common.Api.Llm.Clients;
using CogiArt.Common.Api.McpClient;
using CogiArt.Common.Api.Speech.Stt;
using CogiArt.Ratio.Api.Infrastructure.Llm.Speech;
using CogiArt.Ratio.Api.Infrastructure.Storage;
using CogiArt.Ratio.Api.Infrastructure.Security;
using CogiArt.Ratio.Api.Presentation.Hosting;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// The server mode switched on by configuration: the public origin is the only host, HSTS is sent, the first set-up asks for the code
/// from a file; an unknown mode stops the start.
/// </summary>
[TestFixture]
public class ServerModeApiTests
{
    private const string PublicOrigin = "https://ratio.example.org";
    private const string Password = "test-certificate-password-91ad";
    private const string SessionPath = "/api/session";
    private const int RsaKeyBits = 2048;
    private const string HealthPath = "/health";
    private const string GuardedProbe = "guarded-probe";
    private const string SameMachineHostKey = RatioHostingSettings.SameMachineHostsKey + ":0";
    private const string AllowedEndpointKey = "Ratio:Hosting:AllowedPrivateEndpoints:0";

    // The test server has no socket, so the start check needs a proxy network next to the factory's TCP binding.
    private const string ProxyNetwork = "10.20.0.0/24";

    private string _folder = null!;
    private RatioApiFactory? _factory;

    [SetUp]
    public async Task SetUp()
    {
        await TestDatabase.ResetAsync();
        _folder = Path.Combine(Path.GetTempPath(), $"ratio-server-mode-{Guid.NewGuid():N}");
        Directory.CreateDirectory(_folder);
    }

    [TearDown]
    public void TearDown()
    {
        _factory?.Dispose();
        Directory.Delete(_folder, recursive: true);
    }

    [Test]
    public async Task The_session_answers_on_the_public_origin_as_a_server_with_hsts()
    {
        using var client = StartServer();

        var response = await client.GetAsync(SessionPath);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var state = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        state.GetProperty("serverMode").GetBoolean().ShouldBeTrue();
        state.GetProperty("setupCodeRequired").GetBoolean().ShouldBeTrue();
        response.Headers.Contains("Strict-Transport-Security").ShouldBeTrue();
        response.Headers.GetValues("Content-Security-Policy").ShouldHaveSingleItem();
    }

    [Test]
    public async Task Another_host_is_refused()
    {
        using var client = StartServer();
        using var request = new HttpRequestMessage(HttpMethod.Get, SessionPath);
        request.Headers.Host = "localhost";

        (await client.SendAsync(request)).StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Test]
    public void A_server_guards_outgoing_addresses_and_opens_only_the_configured_ones()
    {
        using var client = StartServer(new Dictionary<string, string?> { [AllowedEndpointKey] = "127.0.0.1:11434" });

        var guard = _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.OutboundAddressGuard;

        guard.Enabled.ShouldBe(true);
        guard.AllowedPrivateEndpoints.ShouldHaveSingleItem().ShouldBe("127.0.0.1:11434");
    }

    [Test]
    public async Task A_server_reaches_the_local_speech_service_on_loopback_without_an_entry_of_the_allow_list()
    {
        await using var speech = await FakeLocalSpeechService.StartAsync();
        using var client = StartServer(new Dictionary<string, string?> { [RatioSpeechSettings.LocalSttUrlKey] = speech.BaseUrl });
        var services = _factory!.Services;
        var options = services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value;
        var address = options.Speech.NormalizedLocalSttUrl.ShouldNotBeNull();

        var health = await services.GetRequiredService<ILocalSttClient>().CheckHealthAsync(address, CancellationToken.None);
        var models = await services.GetRequiredService<ILocalSpeechModelsClient>().ListInstalledAsync(address, CancellationToken.None);

        options.OutboundAddressGuard.IsOn.ShouldBeTrue();
        options.OutboundAddressGuard.AllowedPrivateEndpoints.ShouldBeEmpty();
        health.ShouldBeNull();
        models.ShouldNotBeNull().ShouldBe([FakeLocalSpeechService.ModelId]);
        speech.Paths.ShouldContain(FakeLocalSpeechService.HealthPath);
        using var guarded = services.GetRequiredService<IHttpClientFactory>().CreateClient(LlmHttpClientNames.Llm);
        await Should.ThrowAsync<HttpRequestException>(() => guarded.GetAsync(speech.BaseUrl + GuardedProbe));
        speech.Paths.ShouldNotContain("/" + GuardedProbe);
    }

    [TestCase("127.0.0.1")]
    [TestCase("ollama.example")]
    [TestCase("192.168.1.0/24")]
    [TestCase("169.254.169.254:80")]
    [TestCase("[fe80::1]:80")]
    [TestCase("[::ffff:169.254.169.254]:80")]
    [TestCase("not an entry:x")]
    public void An_unsafe_entry_of_the_allow_list_stops_the_start(string entry) =>
        Should.Throw<Exception>(() => StartServer(new Dictionary<string, string?> { [AllowedEndpointKey] = entry }))
            .ToString().ShouldContain(RatioOutboundGuard.EntryProblem);

    [Test]
    public void A_server_calls_no_https_host_until_the_administrator_names_one_of_this_machine()
    {
        using var client = StartServer();

        var mcpClient = _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.McpClient;

        mcpClient.AllowedHttpsHosts.ShouldBeEmpty();
        mcpClient.HttpsHostsOnThisMachine.ShouldBeTrue();
    }

    [Test]
    public void A_server_takes_the_named_hosts_and_holds_them_to_this_machine()
    {
        using var client = StartServer(new Dictionary<string, string?> { [SameMachineHostKey] = " dictor.example.org " });

        var mcpClient = _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.McpClient;

        mcpClient.AllowedHttpsHosts.ShouldHaveSingleItem().ShouldBe("dictor.example.org");
        mcpClient.HttpsHostsOnThisMachine.ShouldBeTrue();
    }

    [Test]
    public async Task The_setup_knows_three_apps_each_with_a_fixed_list_of_tools()
    {
        using var client = StartServer();
        await client.GetAsync(SessionPath);

        var partners = _factory!.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.McpClient.AppPartners;

        partners.Select(partner => partner.App).ShouldBe(["dictor", "auditus", "visus"]);
        partners[0].ServerName.ShouldBe("cogiart-dictor");
        partners[0].Tools.ShouldBe(["create_draft", "revise_draft", "get_writing_result", "list_drafts", "get_draft"]);
        partners[0].StaysInside.ShouldBeFalse();
        partners[1].ServerName.ShouldBe("cogiart-auditus");
        partners[1].Tools.ShouldBe(
        [
            "list_notes", "count_notes", "get_note", "list_failed_messages", "list_bulk_messages", "search_notes", "list_accounts",
            "get_pipeline_status", "get_token_budget", "get_assistant_state", "explain_auditus",
        ]);
        partners[1].StaysInside.ShouldBeTrue();
        partners[2].ServerName.ShouldBe("cogiart-visus");
        partners[2].Tools.ShouldBe(["get_weather", "search_web", "get_warnings"]);
        partners[2].AllowedTools.ShouldBe(["get_weather", "get_warnings"]);
        partners[2].StaysInside.ShouldBeFalse();
        (await RunAppConnectionCommandAsync("status", "dictor")).ShouldBe((KcAppConnectionCommandLine.SucceededExitCode, "state=none"));
        (await RunAppConnectionCommandAsync("status", "auditus")).ShouldBe((KcAppConnectionCommandLine.SucceededExitCode, "state=none"));
        (await RunAppConnectionCommandAsync("status", "visus")).ShouldBe((KcAppConnectionCommandLine.SucceededExitCode, "state=none"));
        (await RunAppConnectionCommandAsync("status", "stranger")).ExitCode.ShouldBe(KcAppConnectionCommandLine.UsageExitCode);
    }

    [TestCase("https://dictor.example.org")]
    [TestCase("*.example.org")]
    [TestCase("dictor.example.org:443")]
    public void An_entry_that_is_no_host_name_stops_the_start(string entry) =>
        Should.Throw<Exception>(() => StartServer(new Dictionary<string, string?> { [SameMachineHostKey] = entry }))
            .ToString().ShouldContain("AllowedHttpsHosts");

    [Test]
    public void A_local_install_ignores_named_hosts()
    {
        _factory = new RatioApiFactory(settings: new Dictionary<string, string?> { [SameMachineHostKey] = "dictor.example.org" });

        _factory.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.McpClient.AllowedHttpsHosts.ShouldBeEmpty();
    }

    [Test]
    public void A_local_install_keeps_the_guard_off()
    {
        _factory = new RatioApiFactory();

        _factory.Services.GetRequiredService<IOptions<CogiArtCommonOptions>>().Value.OutboundAddressGuard.IsOn.ShouldBeFalse();
    }

    [Test]
    public async Task Forwarded_headers_the_proxy_setting_did_not_take_show_in_the_health_answer()
    {
        using var client = StartServer();
        (await client.GetStringAsync(HealthPath)).ShouldBe("Healthy");

        using var request = new HttpRequestMessage(HttpMethod.Get, SessionPath);
        request.Headers.Add("X-Forwarded-For", "203.0.113.5");
        await client.SendAsync(request);

        (await client.GetStringAsync(HealthPath)).ShouldBe("Degraded");
    }

    [Test]
    public async Task The_owner_commands_work_on_a_server()
    {
        using var client = StartServer();
        await client.GetAsync(SessionPath);

        var (linkExit, link) = await RunOwnerCommandAsync("--setup-link");
        var (lookExit, look) = await RunOwnerCommandAsync("--reset-owner");
        var (resetExit, _) = await RunOwnerCommandAsync("--reset-owner", "--confirm");

        linkExit.ShouldBe(0);
        link.ShouldStartWith(PublicOrigin + "/");
        lookExit.ShouldBe(0);
        look.ShouldContain("No owner exists");
        resetExit.ShouldBe(0);
        File.Exists(Path.Combine(_folder, "data", "setup-code")).ShouldBeFalse();
    }

    [Test]
    public void An_unknown_hosting_mode_stops_the_start()
    {
        _factory = new RatioApiFactory(settings: new Dictionary<string, string?> { [RatioHostingMode.ModeKey] = "Sever" });

        Should.Throw<InvalidOperationException>(() => _factory.CreateClient()).Message.ShouldBe(RatioHostingMode.UnknownModeProblem);
    }

    private async Task<(int ExitCode, string Output)> RunOwnerCommandAsync(params string[] args)
    {
        using var output = new StringWriter();
        using var error = new StringWriter();
        var exitCode = await KcOwnerCommandLine.RunAsync(_factory!.Services, args, output, error);
        return (exitCode, output.ToString() + error);
    }

    private async Task<(int ExitCode, string Output)> RunAppConnectionCommandAsync(params string[] args)
    {
        using var output = new StringWriter();
        var exitCode = await KcAppConnectionCommandLine.RunAsync(
            _factory!.Services, [KcAppConnectionCommandLine.Switch, .. args], TextReader.Null, output, TextWriter.Null);
        return (exitCode, output.ToString().Trim());
    }

    private HttpClient StartServer(IReadOnlyDictionary<string, string?>? extra = null)
    {
        var certificate = Path.Combine(_folder, "keyring.pfx");
        using (var rsa = RSA.Create(RsaKeyBits))
        {
            var request = new CertificateRequest("CN=Ratio server mode test", rsa, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
            using var created = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddYears(1));
            File.WriteAllBytes(certificate, created.Export(X509ContentType.Pkcs12, Password));
        }

        var settings = new Dictionary<string, string?>
        {
            [WebHostDefaults.EnvironmentKey] = "Production",
            [RatioHostingMode.ModeKey] = "Server",
            [RatioHostingMode.PublicOriginKey] = PublicOrigin,
            [RatioDataRoot.Key] = Path.Combine(_folder, "data"),
            [DataProtectionSetup.CertificatePathKey] = certificate,
            [DataProtectionSetup.CertificatePasswordKey] = Password,
        };
        foreach (var (key, value) in extra ?? new Dictionary<string, string?>())
        {
            settings[key] = value;
        }

        _factory = new RatioApiFactory(settings: settings, services: services =>
        {
            services.PostConfigure<CogiArtCommonOptions>(options => options.Hosting.TrustedProxyNetwork = ProxyNetwork);
            services.AddTransient<IStartupFilter, LoopbackCallerFilter>();
        });
        return _factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri(PublicOrigin) });
    }

    private sealed class LoopbackCallerFilter : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            app.Use((context, following) =>
            {
                context.Connection.RemoteIpAddress = IPAddress.Loopback;
                return following(context);
            });
            next(app);
        };
    }
}
