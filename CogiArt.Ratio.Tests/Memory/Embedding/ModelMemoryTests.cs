// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Diagnostics;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Embedding;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// Prints the memory of the process over several rounds of load, long text and release, to see whether it grows. A measurement
/// without a limit of its own; run alone, so that nothing else of the test host is counted more than at the start.
/// </summary>
[TestFixture]
[NonParallelizable]
public class ModelMemoryTests
{
    private const int Rounds = 6;
    private const long BytesPerMegabyte = 1024 * 1024;

    [Test]
    public async Task Memory_over_rounds_of_load_and_release()
    {
        if (RealEmbeddingModel.Folder is not { } folder)
        {
            Assert.Ignore($"Set {RealEmbeddingModel.Variable} to the model folder to run the model.");
            return;
        }

        var clock = new IdleClock();
        using var model = new OnnxEmbeddingModel(folder, clock, new CapturingLogger<OnnxEmbeddingModel>());
        var text = string.Join(' ', Enumerable.Repeat("Der Vertrag mit dem Lieferanten läuft aus.", 500));
        TestContext.Out.WriteLine($"before the first load: {Megabytes()} MB");
        for (var round = 1; round <= Rounds; round++)
        {
            await model.EmbedQueryAsync("Vertrag", CancellationToken.None);
            var loaded = Megabytes();
            await model.EmbedItemAsync(text, CancellationToken.None);
            var afterLongText = Megabytes();
            clock.Advance(EmbeddingModelPins.IdleUnload);
            model.IsLoaded.ShouldBeFalse();
            TestContext.Out.WriteLine(
                $"round {round}: loaded {loaded} MB, after a text of {EmbeddingModelPins.MaxTokens} tokens {afterLongText} MB, released {Megabytes()} MB");
        }
    }

    private static long Megabytes()
    {
        GC.Collect();
        GC.WaitForPendingFinalizers();
        using var process = Process.GetCurrentProcess();
        return process.WorkingSet64 / BytesPerMegabyte;
    }
}
