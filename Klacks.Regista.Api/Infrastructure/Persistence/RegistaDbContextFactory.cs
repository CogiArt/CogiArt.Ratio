// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace Klacks.Regista.Api.Infrastructure.Persistence;

/// <summary>
/// Builds the context for the EF tools (<c>dotnet ef migrations add</c>) with the same provider and naming as the running app; the
/// connection string is only used by commands that touch the database.
/// </summary>
public sealed class RegistaDbContextFactory : IDesignTimeDbContextFactory<RegistaDbContext>
{
    private const string DesignTimeConnectionString = "Host=localhost;Port=5434;Database=regista;Username=postgres;Password=admin";

    public RegistaDbContext CreateDbContext(string[] args)
    {
        var options = new DbContextOptionsBuilder<RegistaDbContext>();
        RegistaDatabaseSetup.Configure(options, RegistaDatabaseName.Require(DesignTimeConnectionString));
        return new RegistaDbContext(options.Options);
    }
}
