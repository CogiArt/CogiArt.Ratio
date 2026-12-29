// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Embedding;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// Which tokens of a too long text reach the model: the first and the last one always, between them the start or the end.
/// No model file is needed.
/// </summary>
[TestFixture]
public class EmbeddingCutTests
{
    private const int Extra = 100;

    private static readonly uint[] TooLong = Enumerable.Range(0, EmbeddingModelPins.MaxTokens + Extra).Select(id => (uint)id).ToArray();

    [TestCase(EmbeddingCut.KeepStart)]
    [TestCase(EmbeddingCut.KeepEnd)]
    public void A_text_within_the_limit_stays_whole(EmbeddingCut cut) =>
        OnnxEmbeddingSession.Cut([0, 7, 8, 2], cut).ShouldBe([0L, 7L, 8L, 2L]);

    [TestCase(EmbeddingCut.KeepStart, 1)]
    [TestCase(EmbeddingCut.KeepEnd, Extra + 1)]
    public void A_longer_text_keeps_the_first_and_last_token_and_one_side(EmbeddingCut cut, int secondId)
    {
        var ids = OnnxEmbeddingSession.Cut(TooLong, cut);

        ids.Length.ShouldBe(EmbeddingModelPins.MaxTokens);
        ids[0].ShouldBe(0);
        ids[1].ShouldBe(secondId);
        ids[^2].ShouldBe(secondId + EmbeddingModelPins.MaxTokens - 3);
        ids[^1].ShouldBe(TooLong[^1]);
    }
}
