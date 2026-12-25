// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Hosting;
using CogiArt.Ratio.Api.Infrastructure.Common;
using CogiArt.Ratio.Api.Infrastructure.Persistence;
using CogiArt.Ratio.Api.Infrastructure.Security;

namespace CogiArt.Ratio.Api.Presentation.Hosting;

/// <summary>
/// What <c>--check-key-ring</c> needs of Ratio: the server asks a new release with it, before the switch, whether it opens the key ring and
/// the secrets of this installation. It uses the methods of the start, and only those that write nothing.
/// </summary>
public static class RatioKeyRingCheck
{
    /// <param name="builder">The builder of the check; its host is never started</param>
    /// <param name="check">Receives the hosting mode, the key ring folder, the purposes of the stored secrets and the database</param>
    public static void Configure(WebApplicationBuilder builder, KcKeyRingCheckSetup check)
    {
        var configuration = builder.Configuration;
        configuration.AddRatioSecretFiles(Environment.GetEnvironmentVariable(SecretFilesConfiguration.DirectoryVariable));
        builder.Services.AddRatioDataProtection(configuration);
        RatioCommonSettings.Apply(check.Common, configuration);
        RatioHostingSettings.Apply(check.Common, configuration);
        check.ConnectionString = configuration.GetConnectionString(RatioDatabaseSetup.ConnectionStringName);
    }
}
