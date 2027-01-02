// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Reflection;
using System.Text.RegularExpressions;
using CogiArt.Ratio.Api.Application.Actions;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.EntityFrameworkCore;
using Shouldly;

namespace CogiArt.Ratio.Tests.Architecture;

/// <summary>
/// The record of actions stays free of content: its rows are ids, numbers, truth values, times and enums plus exactly three capped
/// strings; its migration only creates tables with those columns; one file builds the rows; and only the files listed here name its
/// types, so nothing else (no prompt, no memory pass, no selection) reads it. The numbers of the enums it stores are pinned.
/// </summary>
[TestFixture]
public class ActionRecordGuardTests
{
    private const string MigrationsFolder = "Infrastructure/Persistence/Migrations";
    private const string MigrationPattern = "*_ActionRecord.cs";
    private const string DesignerSuffix = ".Designer.cs";
    private const string UpStart = "void Up(";
    private const string DownStart = "void Down(";
    private const string OperationPattern = @"migrationBuilder\.(\w+)";
    private const string ColumnPattern = @"(\w+) = table\.Column<[^>]+>\(type: ""([^""]+)""";
    private const string Builder = "Application/Actions/ActionCallBuilder.cs";

    private const byte NewObject = 0x73;
    private const BindingFlags Declared =
        BindingFlags.DeclaredOnly | BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

    private static readonly Type[] RowTypes = [typeof(ActionRun), typeof(ActionCall), typeof(ActionCallArgument)];

    private static readonly string[] CappedStrings = ["ActionCall.Tool", "ActionCall.LibraryOutcome", "ActionCallArgument.Name"];

    private static readonly string[] Readers =
    [
        "Application/Actions/",
        "Infrastructure/Persistence/Actions/",
    ];

    [Test]
    public void A_row_can_hold_only_ids_numbers_truth_values_times_enums_and_three_capped_strings()
    {
        var strings = new List<string>();
        foreach (var type in RowTypes)
        {
            foreach (var property in type.GetProperties())
            {
                var actual = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
                if (actual == typeof(string))
                {
                    strings.Add($"{type.Name}.{property.Name}");
                    continue;
                }

                (actual.IsEnum || actual == typeof(Guid) || actual == typeof(int) || actual == typeof(bool) || actual == typeof(DateTime))
                    .ShouldBeTrue($"{type.Name}.{property.Name}");
            }
        }

        strings.ShouldBe(CappedStrings, ignoreOrder: true);
    }

    [Test]
    public void The_model_caps_every_string_column()
    {
        using var context = TestDatabase.CreateContext();

        var strings = RowTypes.SelectMany(type => context.Model.FindEntityType(type)!.GetProperties())
            .Where(property => property.ClrType == typeof(string))
            .Select(property => $"{property.GetColumnName()}:{property.GetMaxLength()}");

        strings.ShouldBe(["tool:128", "library_outcome:32", "name:64"], ignoreOrder: true);
    }

    [Test]
    public void The_migration_only_creates_tables_and_indexes_with_exactly_these_columns()
    {
        var source = File.ReadAllText(Directory
            .GetFiles(Path.Combine(RepositoryPaths.ApiRoot(), MigrationsFolder), MigrationPattern)
            .Single(path => !path.EndsWith(DesignerSuffix, StringComparison.Ordinal)));
        var up = source[source.IndexOf(UpStart, StringComparison.Ordinal)..source.IndexOf(DownStart, StringComparison.Ordinal)];

        Regex.Matches(up, OperationPattern).Select(match => match.Groups[1].Value).Distinct()
            .ShouldBe(["CreateTable", "CreateIndex"], ignoreOrder: true);
        Regex.Matches(up, ColumnPattern).Select(match => $"{match.Groups[1].Value} {match.Groups[2].Value}").ShouldBe(
        [
            "run_id uuid", "owner_id integer", "conversation_id uuid", "started_utc timestamp with time zone", "started_by integer",
            "status integer", "stop_reason integer",
            "id uuid", "run_id uuid", "owner_id integer", "ordinal integer", "called_utc timestamp with time zone", "connection_id uuid",
            "known_app integer", "tool character varying(128)", "reads boolean", "outcome integer", "not_run_reason integer",
            "library_outcome character varying(32)", "history_cut boolean", "withheld boolean", "owner_act integer",
            "confirm_reason integer", "pasted_before boolean", "remembered_pasted_before boolean", "results_before boolean",
            "brought_content boolean", "unknown_arguments integer",
            "call_id uuid", "position integer", "owner_id integer", "name character varying(64)", "origin integer", "compared boolean",
        ]);
    }

    [Test]
    public void Only_the_builder_builds_rows()
    {
        // The compiled code, so that target-typed new() and collection expressions are caught too.
        var building = typeof(ActionCallBuilder).Assembly.GetTypes()
            .Where(type => !RowTypes.Contains(Outermost(type)))
            .SelectMany(type => type.GetMethods(Declared).Cast<MethodBase>().Concat(type.GetConstructors(Declared)))
            .Where(Builds)
            .Select(method => Outermost(method.DeclaringType!))
            .Distinct();

        building.ShouldBe([typeof(ActionCallBuilder)]);
    }

    [Test]
    public void Nothing_switches_on_the_logging_of_database_values()
    {
        SourceTokenScan.ScanApi(["EnableSensitiveDataLogging"], []).ShouldBeEmpty();
    }

    private static Type Outermost(Type type) => type.DeclaringType is { } outer ? Outermost(outer) : type;

    private static bool Builds(MethodBase method)
    {
        var code = method.GetMethodBody()?.GetILAsByteArray() ?? [];
        for (var index = 0; index + sizeof(int) < code.Length; index++)
        {
            if (code[index] == NewObject && Constructed(method.Module, BitConverter.ToInt32(code, index + 1)) is { } type && RowTypes.Contains(type))
            {
                return true;
            }
        }

        return false;
    }

    private static Type? Constructed(Module module, int token)
    {
        try
        {
            return module.ResolveMethod(token)?.DeclaringType;
        }
        catch (Exception exception) when (exception is ArgumentException or BadImageFormatException)
        {
            // The byte was not the instruction but part of another one's operand.
            return null;
        }
    }

    [Test]
    public void Only_the_record_itself_names_the_rows()
    {
        var naming = new Regex(@"\b(ActionCall|ActionRun|ActionCallArgument|ActionEntry)\b|Set<Action");

        RepositoryPaths.ApiSourceFiles()
            .Select(RepositoryPaths.Relative)
            .Where(path => !Readers.Any(folder => path.StartsWith(folder, StringComparison.Ordinal)))
            .Where(path => naming.IsMatch(File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), path))))
            .ShouldBeEmpty();
    }

    [Test]
    public void Only_the_count_reads_rows()
    {
        var archive = File.ReadAllText(Path.Combine(RepositoryPaths.ApiRoot(), "Infrastructure/Persistence/Actions/ActionRecordArchive.cs"));

        Regex.Matches(archive, @"\.(CountAsync|ToListAsync|ToArrayAsync|FirstAsync|FirstOrDefaultAsync|SingleAsync|SingleOrDefaultAsync|FindAsync|Select|AsAsyncEnumerable)\b")
            .Select(match => match.Groups[1].Value)
            .ShouldBe(["CountAsync"]);
    }

    [Test]
    public void The_stored_numbers_of_the_status_and_stop_reason_do_not_move()
    {
        Enum.GetValues<OrchestrationRunStatus>().Select(value => $"{value}={(int)value}")
            .ShouldBe(["Working=0", "AwaitingConfirmation=1", "Answered=2", "Stopped=3"]);
        Enum.GetValues<OrchestrationStopReason>().Select(value => $"{value}={(int)value}").ShouldBe(
        [
            "None=0", "NoModel=1", "ModelFailed=2", "RoundLimit=3", "TimeBudget=4", "TokenBudget=5", "RunExpired=6", "Cancelled=7",
            "Interrupted=8", "OwnValuesUnknown=9",
        ]);
    }
}
