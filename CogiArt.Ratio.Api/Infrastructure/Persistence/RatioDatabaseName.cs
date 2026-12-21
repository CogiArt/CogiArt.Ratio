// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Npgsql;

namespace CogiArt.Ratio.Api.Infrastructure.Persistence;

/// <summary>
/// The start gate for the database: Ratio only ever opens a database whose name starts with <see cref="RequiredPrefix"/> (ordinal,
/// lower case, as PostgreSQL compares names literally). Any other name, a missing name or an unreadable connection string stops the
/// start before a connection is opened.
/// </summary>
public static class RatioDatabaseName
{
    public const string RequiredPrefix = "ratio";

    /// <param name="connectionString">The configured connection string; it is parsed, never opened</param>
    /// <returns>The connection string unchanged</returns>
    public static string Require(string? connectionString)
    {
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw Refused("the connection string is empty");
        }

        string? database;
        try
        {
            database = new NpgsqlConnectionStringBuilder(connectionString).Database;
        }
        catch (ArgumentException)
        {
            throw Refused("the connection string cannot be parsed");
        }

        if (database is null || !database.StartsWith(RequiredPrefix, StringComparison.Ordinal))
        {
            throw Refused($"it names the database '{database}'");
        }

        return connectionString;
    }

    private static InvalidOperationException Refused(string reason) =>
        new($"Ratio starts only with a database whose name starts with '{RequiredPrefix}'; refused because {reason}.");
}
