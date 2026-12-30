// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Infrastructure.Persistence;
using CogiArt.Ratio.Api.Infrastructure.Security;
using CogiArt.Ratio.Api.Infrastructure.Storage;
using CogiArt.Ratio.Api.Presentation.Constants;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging.EventLog;
using Microsoft.Net.Http.Headers;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>
/// Starts the real application in memory against the test database <c>ratio_test</c>, with a temporary data root and key ring below
/// it (both deleted with the factory; without it a test start would overwrite the instance secret of the running Ratio), a binding URL on a dynamic loopback port and a UI root that does not exist. The speech area is on in Ratio, so the local
/// speech address points to a closed loopback port (unless the settings name another): no test host ever reaches the owner's running
/// Klacks.Stt on the address of <c>appsettings.json</c>; the test database holds no McpClient connection (reset before each
/// test), so no test host calls a real MCP server. A guarded client sends the request header and the page's own <c>Origin</c>, as the
/// browser does on every write.
/// </summary>
/// <param name="settings">Further configuration values, applied after the defaults</param>
/// <param name="services">Further test services (for example a scripted language model), registered after the app's</param>
internal sealed class RatioApiFactory(
    IReadOnlyDictionary<string, string?>? settings = null, Action<IServiceCollection>? services = null) : WebApplicationFactory<Program>
{
    private const string UrlsKey = "urls";
    private const string LoopbackAnyPortUrl = "http://127.0.0.1:0";
    internal const string UnusedLocalSttUrl = "http://127.0.0.1:9/";
    private const string UiRootPathKey = "Ui:RootPath";
    private const string LocalSttUrlKey = "Speech:LocalSttUrl";
    private const string ConnectionStringKey = "ConnectionStrings:" + RatioDatabaseSetup.ConnectionStringName;

    private string _dataRoot = Path.Combine(Path.GetTempPath(), $"ratio-api-tests-{Guid.NewGuid():N}");

    /// <summary>The data root; a later factory that gets it starts as the same installation, as after a restart.</summary>
    internal string DataRoot { get => _dataRoot; init => _dataRoot = value; }

    /// <summary>Leaves the data root for a later factory.</summary>
    internal bool KeepData { get; set; }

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
        builder.UseSetting(RatioDataRoot.Key, _dataRoot);
        builder.UseSetting(DataProtectionSetup.KeyRingPathKey, Path.Combine(_dataRoot, RatioDataRoot.KeyRingFolder));
        builder.UseSetting(LocalSttUrlKey, UnusedLocalSttUrl);
        builder.UseSetting(UiRootPathKey, Path.Combine(Path.GetTempPath(), $"ratio-no-ui-{Guid.NewGuid():N}"));
        foreach (var (key, value) in settings ?? new Dictionary<string, string?>())
        {
            builder.UseSetting(key, value);
        }

        builder.ConfigureTestServices(collection =>
        {
            collection.RemoveAll<DbContextOptions<RatioDbContext>>();
            collection.RemoveAll<IDbContextOptionsConfiguration<RatioDbContext>>();
            collection.AddDbContext<RatioDbContext>(options => TestDatabase.Configure(options));
            // Several hosts share this process, and one closing the Windows event log breaks another that still writes to it.
            foreach (var eventLog in collection.Where(service => service.ImplementationType?.Name == nameof(EventLogLoggerProvider)).ToList())
            {
                collection.Remove(eventLog);
            }

            services?.Invoke(collection);
        });
    }

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && !KeepData && Directory.Exists(_dataRoot))
        {
            Directory.Delete(_dataRoot, recursive: true);
        }
    }
}
