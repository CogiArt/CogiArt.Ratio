// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Ratio.Api.Application.Promises;
using Shouldly;

namespace CogiArt.Ratio.Tests.Promises;

/// <summary>The two instructions are the measured wordings word for word: their hashes were taken from the measuring script.</summary>
[TestFixture]
public class PromiseWordingTests
{
    [Test]
    public void The_finder_instruction_is_the_measured_one() =>
        Hash(PromiseInstructions.Find).ShouldBe("6CB91415ED90F077931276941E9324B185544271E523D0C72B27ACFDA20071CB");

    [Test]
    public void The_guard_instruction_is_the_measured_one() =>
        Hash(PromiseInstructions.Guard).ShouldBe("8B4E16B6F80F7AA8C3F432518AFFA7D7F66841F73FFD3A15C49D186E008A95B7");

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
