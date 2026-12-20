// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Infrastructure.Persistence;
using Klacks.Regista.Api.Infrastructure.Security;
using Klacks.Regista.Api.Presentation.Constants;
using Klacks.Regista.Tests.Integration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Net.Http.Headers;

namespace Klacks.Regista.Tests.Api;

/// <summary>
/// Starts the real application in memory against the test database <c>regista_test</c>, with a temporary key ring (deleted with the
/// factory), a binding URL on a dynamic loopback port and a UI root that does not exist. The speech area is on in Regista, so the local
/// speech address points to a closed loopback port (unless the settings name another): no test host ever reaches the owner's running
/// Klacks.Stt on the address of <c>appsettings.json</c>; the test database holds no McpClient connection (reset before each
/// test), so no test host calls a real MCP server. A guarded client sends the request header and the page's own <c>Origin</c>, as the
/// browser does on every write.
/// </summary>
/// <param name="settings">Further configuration values, applied after the defaults</param>
/// <param name="services">Further test services (for example a scripted language model), registered after the app's</param>
internal sealed class RegistaApiFactory(
    IReadOnlyDictionary<string, string?>? settings = null, Action<IServiceCollection>? services = null) : WebApplicationFactory<Program>
{
    private const string UrlsKey = "urls";
    private const string LoopbackAnyPortUrl = "http://127.0.0.1:0";
    internal const string UnusedLocalSttUrl = "http://127.0.0.1:9/";
    private const string UiRootPathKey = "Ui:RootPath";
    private const string LocalSttUrlKey = "Speech:LocalSttUrl";
    private const string ConnectionStringKey = "ConnectionStrings:" + RegistaDatabaseSetup.ConnectionStringName;

    private readonly string _keyRingPath = Path.Combine(Path.GetTempPath(), $"regista-api-tests-{Guid.NewGuid():N}");

    internal HttpClient CreateGuardedClient()
    {
        var client = CreateClient();
        client.DefaultRequestHeaders.Add(RequestGuardHeaders.RequiredHeaderName, RequestGuardHeaders.RequiredHeaderValue);
        client.DefaultRequestHeaders.Add(HeaderNames.Origin, client.BaseAddress!.GetLeftPart(UriPartial.Authority));
        return client;
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseSetting(ConnectionStringKey, TestDatabase.ConnectionString);
        builder.UseSetting(UrlsKey, LoopbackAnyPortUrl);
        builder.UseSetting(DataProtectionSetup.KeyRingPathKey, _keyRingPath);
        builder.UseSetting(LocalSttUrlKey, UnusedLocalSttUrl);
        builder.UseSetting(UiRootPathKey, Path.Combine(Path.GetTempPath(), $"regista-no-ui-{Guid.NewGuid():N}"));
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(collection =>
        {
            collection.RemoveAll<DbContextOptions<RegistaDbContext>>();
            collection.RemoveAll<IDbContextOptionsConfiguration<RegistaDbContext>>();
            collection.AddDbContext<RegistaDbContext>(options => TestDatabase.Configure(options));
            services?.Invoke(collection);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(_keyRingPath))
        {
            Directory.Delete(_keyRingPath, recursive: true);
        }
    }
}
