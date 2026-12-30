// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Tests.Integration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Console;
using Microsoft.Extensions.Logging.EventLog;
using Shouldly;

namespace CogiArt.Ratio.Tests.Api;

/// <summary>A test host logs to every provider of the app except the Windows event log.</summary>
[TestFixture]
[NonParallelizable]
public class RatioApiFactoryTests
{
    [Test]
    public async Task A_host_of_the_factory_has_no_event_log_provider()
    {
        await TestDatabase.ResetAsync();
        await using var factory = new RatioApiFactory();

        var providers = factory.Services.GetServices<ILoggerProvider>().ToList();

        providers.OfType<ConsoleLoggerProvider>().ShouldNotBeEmpty();
        providers.Select(provider => provider.GetType().Name).ShouldNotContain(nameof(EventLogLoggerProvider));
    }
}
