// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Infrastructure.Persistence;
using CogiArt.Ratio.Tests.Integration;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// Ratio opens only a database whose name starts with <c>regista</c>, and the tests only <c>ratio_test</c>; a Dictor, Auditus or
/// Klacks database is refused before any connection is opened.
/// </summary>
[TestFixture]
public class DatabaseNameGuardTests
{
    private const string Template = "Host=localhost;Port=5434;Database={0};Username=postgres;Password=admin";

    [TestCase("ratio")]
    [TestCase("ratio_test")]
    public void The_app_accepts_a_ratio_database(string database)
    {
        Should.NotThrow(() => RatioDatabaseName.Require(string.Format(Template, database)));
    }

    [TestCase("dictor")]
    [TestCase("klacks")]
    [TestCase("Ratio")]
    [TestCase("")]
    public void The_app_refuses_another_database(string database)
    {
        Should.Throw<InvalidOperationException>(() => RatioDatabaseName.Require(string.Format(Template, database)));
    }

    [TestCase("ratio")]
    [TestCase("dictor_test")]
    public void The_tests_refuse_every_database_but_ratio_test(string database)
    {
        Should.Throw<InvalidOperationException>(() => TestDatabaseGuard.Require(string.Format(Template, database)));
    }
}
