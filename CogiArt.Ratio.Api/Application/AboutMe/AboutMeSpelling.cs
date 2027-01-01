// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Text.RegularExpressions;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// The one place where words of Ratio reach the pre-fill: the speech recognition tore a word apart («Ein Wicklung») and the reply right
/// after it writes the same in fewer words, one of them new, with at most two letters changed. Anything less alike, a word merely left out, a reply that repeats what was said or an
/// objection of the owner right after it keeps the owner's words.
/// </summary>
internal static partial class AboutMeSpelling
{
    private const int MinLetters = 10;
    private const int MaxChangedLetters = 2;
    private const string PartJoin = ", ";

    /// <summary>The parts of a list, each in the spelling that counts.</summary>
    /// <param name="listed">Pastimes or subjects divided by commas, or null</param>
    /// <param name="maxLength">The length of the field; a longer spelling leaves the list as it was</param>
    /// <param name="messages">The messages of the conversation, oldest first</param>
    public static string? Corrected(string? listed, int maxLength, IReadOnlyList<RunMessageView> messages)
    {
        var spelled = listed is null ? null : string.Join(PartJoin, listed.Split(PartJoin).Select(part => Spelled(part, messages)));
        return spelled?.Length <= maxLength ? spelled : listed;
    }

    private static string Spelled(string part, IReadOnlyList<RunMessageView> messages)
    {
        var letters = Letters(part);
        var said = Enumerable.Range(0, messages.Count)
            .LastOrDefault(index => AboutMePrefillReader.Speech(messages[index]).Contains(part, StringComparison.OrdinalIgnoreCase), -1);
        if (letters.Length < MinLetters || said < 0 || said + 1 >= messages.Count || messages[said + 1].Role != RunMessageRole.Assistant)
        {
            return part;
        }

        var reply = messages[said + 1].Text;
        var next = messages.Skip(said + 1).Select(AboutMePrefillReader.Speech).FirstOrDefault(speech => speech.Length > 0);
        if (reply.Contains(part, StringComparison.OrdinalIgnoreCase) || (next is not null && AboutMeCorrections.Objects(next)))
        {
            return part;
        }

        var own = Words(part).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return InFewerWords(reply, Word().Count(part))
            .Where(words => Words(words).Any(word => !own.Contains(word)))
            .Select(words => (Words: words, Changed: Changed(letters, Letters(words))))
            .Where(found => found.Changed <= MaxChangedLetters)
            .OrderBy(found => found.Changed)
            .Select(found => found.Words)
            .FirstOrDefault(part);
    }

    // Every run of fewer words of the reply, never across a comma or the end of a sentence.
    private static IEnumerable<string> InFewerWords(string reply, int count)
    {
        foreach (var run in WordRun().Matches(reply).Select(match => match.Value))
        {
            var words = Word().Matches(run);
            for (var first = 0; first < words.Count; first++)
            {
                for (var last = first; last < words.Count && last - first + 1 < count; last++)
                {
                    yield return run[words[first].Index..(words[last].Index + words[last].Length)];
                }
            }
        }
    }

    private static IEnumerable<string> Words(string text) => Word().Matches(text).Select(word => word.Value);

    private static string Letters(string text) => string.Concat(text.Where(char.IsLetter)).ToLowerInvariant();

    // The letters to add, drop or replace to get from one to the other.
    private static int Changed(string from, string to)
    {
        if (Math.Abs(from.Length - to.Length) > MaxChangedLetters)
        {
            return int.MaxValue;
        }

        var above = Enumerable.Range(0, to.Length + 1).ToArray();
        for (var row = 1; row <= from.Length; row++)
        {
            var current = new int[to.Length + 1];
            current[0] = row;
            for (var column = 1; column <= to.Length; column++)
            {
                var replaced = above[column - 1] + (from[row - 1] == to[column - 1] ? 0 : 1);
                current[column] = Math.Min(replaced, Math.Min(above[column], current[column - 1]) + 1);
            }

            above = current;
        }

        return above[to.Length];
    }

    [GeneratedRegex(@"[\p{L}'’\-]+")]
    private static partial Regex Word();

    [GeneratedRegex(@"[\p{L}'’\-]+(?: +[\p{L}'’\-]+)*")]
    private static partial Regex WordRun();
}
