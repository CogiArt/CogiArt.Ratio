// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence;

/// <summary>
/// Builds the context for the EF tools (<c>dotnet ef migrations add</c>) with the same provider and naming as the running app; the
/// connection string is only used by commands that touch the database.
/// </summary>
public sealed class RatioDbContextFactory : IDesignTimeDbContextFactory<RatioDbContext>
{
    private const string DesignTimeConnectionString = "Host=localhost;Port=5434;Database=regista;Username=postgres;Password=admin";

    public RatioDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<RatioDbContext>();
        RatioDatabaseSetup.Configure(options, RatioDatabaseName.Require(DesignTimeConnectionString));
        return new RatioDbContext(options.Options);
    }
}
