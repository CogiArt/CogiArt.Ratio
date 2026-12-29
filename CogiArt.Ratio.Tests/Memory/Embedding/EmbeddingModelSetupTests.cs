// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Runtime.InteropServices;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Embedding;
using CogiArt.Ratio.Api.Infrastructure.Persistence.Memory;
using CogiArt.Ratio.Tests.Api;
using CogiArt.Ratio.Tests.Architecture;
using CogiArt.Ratio.Tests.Integration;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// Which model is registered, what a folder that cannot be used does (never an error at start), that the fetch script pins what the
/// code checks, and that the telemetry variable of ONNX Runtime is set before the runtime is used (it has an effect on Linux only).
/// No model file is needed.
/// </summary>
[TestFixture]
[NonParallelizable]
public class EmbeddingModelSetupTests
{
    private string _folder = null!;

    [SetUp]
    public void SetUp() => _folder = Directory.CreateTempSubdirectory("ratio-embedding-").FullName;

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [TestCase(null)]
    [TestCase("")]
    [TestCase("  ")]
    public void Without_a_folder_there_is_no_model(string? folder) => Registered(folder).ShouldBeOfType<NoEmbeddingModel>();

    [Test]
    public void A_folder_registers_the_onnx_model_which_is_unavailable_when_it_is_empty()
    {
        var model = Registered(_folder).ShouldBeOfType<OnnxEmbeddingModel>();

        model.IsAvailable.ShouldBeFalse();
    }

    [Test]
    public void A_folder_that_does_not_exist_or_is_relative_cannot_be_used()
    {
        new EmbeddingModelFiles(Path.Combine(_folder, "nowhere")).Problem().ShouldBe("the model folder does not exist");
        new EmbeddingModelFiles("models").Problem().ShouldBe("the model folder is not an absolute path");
    }

    [Test]
    public void A_missing_file_and_a_wrong_sum_are_named()
    {
        new EmbeddingModelFiles(_folder).Problem().ShouldBe("the file tokenizer.json is missing");
        File.WriteAllText(Path.Combine(_folder, EmbeddingModelPins.TokenizerFile), "not the tokenizer");
        new EmbeddingModelFiles(_folder).Problem().ShouldBe("the file tokenizer.json does not have the pinned SHA-256");
    }

    [Test]
    public async Task The_app_starts_with_a_folder_that_cannot_be_used()
    {
        await TestDatabase.ResetAsync();
        await using var factory = new RatioApiFactory(
            new Dictionary<string, string?> { [RatioEmbeddingSettings.ModelDirectoryKey] = _folder });

        var response = await factory.CreateClient().GetAsync("/health");

        response.IsSuccessStatusCode.ShouldBeTrue();
        factory.Services.GetRequiredService<IEmbeddingModel>().IsAvailable.ShouldBeFalse();
    }

    [Test]
    public void The_fetch_script_pins_what_the_code_checks()
    {
        var script = RepositoryFile("deploy", "fetch-embedding-model.sh");

        foreach (var line in new[]
        {
            $"readonly name={EmbeddingModelPins.Name}",
            $"readonly revision={EmbeddingModelPins.Revision}",
            $"  \"{EmbeddingModelPins.ModelFile} {EmbeddingModelPins.ModelSha256}\"",
            $"  \"{EmbeddingModelPins.TokenizerFile} {EmbeddingModelPins.TokenizerSha256}\"",
        })
        {
            script.ReplaceLineEndings("\n").Split('\n').ShouldContain(line);
        }
    }

    [Test]
    public void The_model_id_carries_the_revision_and_the_token_limit()
    {
        var parts = EmbeddingModelPins.ModelId.Split(':');

        parts[0].ShouldBe(EmbeddingModelPins.Name);
        parts[1].Length.ShouldBeGreaterThanOrEqualTo(8);
        EmbeddingModelPins.Revision.ShouldStartWith(parts[1]);
        parts[^1].ShouldBe($"t{EmbeddingModelPins.MaxTokens}");
    }

    /// <summary>What this pins: the variable is set in the process and, on Unix, in the C library. On Windows nothing reads it.</summary>
    [Test]
    public void The_telemetry_variable_of_the_runtime_is_set_for_native_code_too()
    {
        OnnxRuntimeTelemetry.Disable();

        Environment.GetEnvironmentVariable(OnnxRuntimeTelemetry.Variable).ShouldBe(OnnxRuntimeTelemetry.Disabled);
        if (!OperatingSystem.IsWindows())
        {
            Marshal.PtrToStringUTF8(GetUnixVariable(OnnxRuntimeTelemetry.Variable)).ShouldBe(OnnxRuntimeTelemetry.Disabled);
        }
    }

    [Test]
    public void The_environment_file_of_a_server_sets_the_telemetry_variable() =>
        RepositoryFile("deploy", "ratio.env.example").ReplaceLineEndings("\n").Split('\n')
            .ShouldContain($"{OnnxRuntimeTelemetry.Variable}={OnnxRuntimeTelemetry.Disabled}");

    [Test]
    public void Only_the_session_uses_the_runtime_and_it_sets_the_variable_before_its_first_call()
    {
        var users = RepositoryPaths.OwnApiSourceFiles()
            .Where(path => File.ReadAllText(path).Contains("Microsoft.ML.OnnxRuntime", StringComparison.Ordinal))
            .Select(Path.GetFileName)
            .ToList();
        users.ShouldBe(["OnnxEmbeddingSession.cs"]);

        var source = RepositoryFile("CogiArt.Ratio.Api", "Infrastructure", "Embedding", "OnnxEmbeddingSession.cs");
        var constructor = source[source.IndexOf("public OnnxEmbeddingSession(", StringComparison.Ordinal)..];
        var disabled = constructor.IndexOf("OnnxRuntimeTelemetry.Disable()", StringComparison.Ordinal);

        disabled.ShouldBeGreaterThan(0);
        foreach (var call in new[] { "OrtEnv.", "SessionOptions", "new InferenceSession" })
        {
            constructor.IndexOf(call, StringComparison.Ordinal).ShouldBeGreaterThan(disabled, call);
        }
    }

    private static string RepositoryFile(params string[] parts) =>
        File.ReadAllText(Path.Combine([RepositoryPaths.RepositoryRoot(), .. parts]));

    private static IEmbeddingModel Registered(string? folder)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<IConfiguration>(new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?> { [RatioEmbeddingSettings.ModelDirectoryKey] = folder })
            .Build());
        services.AddRatioMemory();
        return services.BuildServiceProvider().GetRequiredService<IEmbeddingModel>();
    }

    [DllImport("libc", EntryPoint = "getenv")]
    private static extern IntPtr GetUnixVariable([MarshalAs(UnmanagedType.LPUTF8Str)] string name);
}
