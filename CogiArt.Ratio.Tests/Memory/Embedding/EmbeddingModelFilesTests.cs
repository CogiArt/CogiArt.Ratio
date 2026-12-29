// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Infrastructure.Embedding;
using Shouldly;

namespace CogiArt.Ratio.Tests.Memory.Embedding;

/// <summary>
/// The check of the model folder over small files with their own pins: a wrong model beside a right tokenizer, the repeated check
/// after a change, and what an unchanged size and time hide. No model file is needed.
/// </summary>
[TestFixture]
public class EmbeddingModelFilesTests
{
    private const string Tokenizer = "the tokenizer";
    private const string Model = "the model";
    private const string WrongModel = "file onnx/model.onnx does not have the pinned SHA-256";

    private string _folder = null!;

    [SetUp]
    public void SetUp()
    {
        _folder = Directory.CreateTempSubdirectory("ratio-model-files-").FullName;
        Write(EmbeddingModelPins.TokenizerFile, Tokenizer);
        Write(EmbeddingModelPins.ModelFile, Model);
    }

    [TearDown]
    public void TearDown() => Directory.Delete(_folder, recursive: true);

    [Test]
    public void A_wrong_model_beside_a_right_tokenizer_is_named()
    {
        Write(EmbeddingModelPins.ModelFile, "another model");

        Files().Problem().ShouldBe("the " + WrongModel);
    }

    [Test]
    public void A_file_changed_after_a_successful_check_is_refused_by_the_next_one()
    {
        var files = Files();
        files.Problem().ShouldBeNull();
        Write(EmbeddingModelPins.ModelFile, "another model");

        files.Problem().ShouldBe("the " + WrongModel);
        files.Problem().ShouldBe("the " + WrongModel);
    }

    [Test]
    public void The_same_size_with_a_new_write_time_is_hashed_again()
    {
        var files = Files();
        files.Problem().ShouldBeNull();
        var written = File.GetLastWriteTimeUtc(PathOf(EmbeddingModelPins.ModelFile));
        Write(EmbeddingModelPins.ModelFile, "THE MODEL");
        File.SetLastWriteTimeUtc(PathOf(EmbeddingModelPins.ModelFile), written.AddSeconds(2));

        files.Problem().ShouldBe("the " + WrongModel);
    }

    [Test]
    public void The_same_size_and_write_time_are_taken_as_the_checked_file()
    {
        var files = Files();
        files.Problem().ShouldBeNull();
        var written = File.GetLastWriteTimeUtc(PathOf(EmbeddingModelPins.ModelFile));
        Write(EmbeddingModelPins.ModelFile, "THE MODEL");
        File.SetLastWriteTimeUtc(PathOf(EmbeddingModelPins.ModelFile), written);

        files.Problem().ShouldBeNull();
    }

    private EmbeddingModelFiles Files() => new(
        _folder, [(EmbeddingModelPins.TokenizerFile, Sum(Tokenizer)), (EmbeddingModelPins.ModelFile, Sum(Model))]);

    private string PathOf(string file) => Path.Combine(_folder, file);

    private void Write(string file, string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(PathOf(file))!);
        File.WriteAllText(PathOf(file), content);
    }

    private static string Sum(string content) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(content)));
}
