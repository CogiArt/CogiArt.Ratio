// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using Klacks.Regista.Api.Infrastructure.Persistence;
using Klacks.Regista.Tests.Integration;
using Shouldly;

namespace Klacks.Regista.Tests.Architecture;

/// <summary>
/// Regista opens only a database whose name starts with <c>regista</c>, and the tests only <c>regista_test</c>; a Pennino, Distill or
/// Klacks database is refused before any connection is opened.
/// </summary>
[TestFixture]
public class DatabaseNameGuardTests
{
    private const string Template = "Host=localhost;Port=5434;Database={0};Username=postgres;Password=admin";

    [TestCase("regista")]
    [TestCase("regista_test")]
    public void The_app_accepts_a_regista_database(string database)
    {
        Should.NotThrow(() => RegistaDatabaseName.Require(string.Format(Template, database)));
    }

    [TestCase("pennino")]
    [TestCase("klacks")]
    [TestCase("Regista")]
    [TestCase("")]
    public void The_app_refuses_another_database(string database)
    {
        Should.Throw<InvalidOperationException>(() => RegistaDatabaseName.Require(string.Format(Template, database)));
    }

    [TestCase("regista")]
    [TestCase("pennino_test")]
    public void The_tests_refuse_every_database_but_regista_test(string database)
    {
        Should.Throw<InvalidOperationException>(() => TestDatabaseGuard.Require(string.Format(Template, database)));
    }
}
