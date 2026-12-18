// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Microsoft.EntityFrameworkCore;

namespace Klacks.Regista.Api.Infrastructure.Persistence;

/// <summary>
/// Registers Regista's database context (PostgreSQL, snake_case names) with the connection string <c>ConnectionStrings:Default</c>,
/// after <see cref="RegistaDatabaseName.Require"/> has accepted its database name.
/// </summary>
public static class RegistaDatabaseSetup
{
    public const string ConnectionStringName = "Default";

    /// <param name="services">The service collection that receives the context</param>
    /// <param name="configuration">Application configuration; supplies the connection string</param>
    public static IServiceCollection AddRegistaDatabase(this IServiceCollection services, IConfiguration configuration)
    {
        var connectionString = RegistaDatabaseName.Require(configuration.GetConnectionString(ConnectionStringName));
        return services.AddDbContext<RegistaDbContext>(options => Configure(options, connectionString));
    }

    /// <param name="options">The options builder to configure</param>
    /// <param name="connectionString">An accepted connection string</param>
    public static DbContextOptionsBuilder Configure(DbContextOptionsBuilder options, string connectionString)
    {
        options.UseNpgsql(connectionString).UseSnakeCaseNamingConvention();
        return options;
    }
}
