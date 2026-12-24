// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence.Vectors;

/// <summary>
/// Builds the vector context for the EF tools, with the development database of <see cref="RatioDbContextFactory"/>.
/// </summary>
public sealed class VectorDbContextFactory : IDesignTimeDbContextFactory<VectorDbContext>
{
    private const string DesignTimeConnectionString = "Host=localhost;Port=5434;Database=ratio;Username=postgres;Password=admin";

    public VectorDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<VectorDbContext>();
        VectorDatabaseSetup.Configure(options, RatioDatabaseName.Require(DesignTimeConnectionString));
        return new VectorDbContext(options.Options);
    }
}
