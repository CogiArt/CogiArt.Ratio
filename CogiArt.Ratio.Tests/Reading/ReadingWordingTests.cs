// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Security.Cryptography;
using System.Text;
using CogiArt.Ratio.Api.Application.Reading;
using Shouldly;

namespace CogiArt.Ratio.Tests.Reading;

/// <summary>The two instructions are the measured wordings word for word: their hashes were taken from the measuring scripts.</summary>
[TestFixture]
public class ReadingWordingTests
{
    [Test]
    public void The_long_turn_instruction_is_the_measured_one() =>
        Hash(ReadingInstructions.LongTurns).ShouldBe("C4C9F2F75996E5ABBAEB53D8A4A4F6DB6536D17755B080F845A93F12728936DC");

    [Test]
    public void The_second_question_is_the_measured_one_with_one_message() =>
        Hash(ReadingInstructions.SecondQuestion).ShouldBe("35162E135A01AA5587D002F8C0543DEA72CDF3B7BB46CE9AAF9CF92557A37C25");

    private static string Hash(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)));
}
