// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using System.Globalization;
using System.Text.Json;

namespace CogiArt.Ratio.Api.Application.Reading;

/// <summary>
/// The second question about one candidate, in the measured shape, and its answer, read as the measured script reads it and failing
/// closed: anything unclear blocks.
/// </summary>
public static class SecondQuestionCall
{
    private const string Shape = "Sentence: {0}\n\nMessages:\n{1}\n\nStored entries:\n{2}";
    private const string MessageFormat = "{0}. {1}";
    private const string IdFormat = "i{0:00}";
    private const string LineFormat = "{0} ({1}): {2}";
    private const string MessagesKey = "messages";
    private const string SentenceKey = "sentence";
    private const string RelationKey = "relation";
    private const string ItemKey = "item";
    private const string NoneWord = "none";
    private const string SameWord = "same";
    private const string AgainstWord = "against";
    private const int RootKeys = 4;
    private static readonly string[] Subjects = [NoneWord, "health", "faith", "politics", "love life", "origin", "money troubles"];

    /// <param name="sentence">The candidate as a sentence</param>
    /// <param name="messages">The messages it rests on</param>
    /// <param name="entries">The stored entries, ids given by their place</param>
    public static string Question(string sentence, IReadOnlyList<string> messages, IReadOnlyList<SecondQuestionEntry> entries) =>
        string.Format(
            CultureInfo.InvariantCulture, Shape, sentence, Numbered(messages),
            string.Join('\n', entries.Select((entry, index) => string.Format(CultureInfo.InvariantCulture, LineFormat, Id(index), entry.State, entry.Text))));

    /// <summary>The messages as a question about one sentence lists them.</summary>
    public static string Numbered(IEnumerable<string> messages) =>
        string.Join('\n', messages.Select((message, index) => string.Format(CultureInfo.InvariantCulture, MessageFormat, index + 1, message)));

    /// <param name="answer">The model's answer</param>
    /// <param name="messageCount">How many messages the question listed; the answer has to judge each</param>
    /// <param name="entryCount">How many entries the question listed</param>
    public static SecondVerdict Read(string? answer, int messageCount, int entryCount)
    {
        if (ReadingJson.Object(answer) is not { } root || root.EnumerateObject().Count() != RootKeys
            || !root.TryGetProperty(MessagesKey, out var messages) || messages.ValueKind != JsonValueKind.Array || messages.GetArrayLength() != messageCount
            || !root.TryGetProperty(SentenceKey, out var sentence) || !root.TryGetProperty(RelationKey, out var relationValue)
            || !root.TryGetProperty(ItemKey, out var item))
        {
            return SecondVerdict.Unclear;
        }

        var said = messages.EnumerateArray().Append(sentence).Select(Word).ToList();
        var relation = Word(relationValue);
        if (said.Any(subject => !Subjects.Contains(subject, StringComparer.Ordinal))
            || relation is not (NoneWord or SameWord or AgainstWord)
            || (relation == NoneWord) != (item.ValueKind == JsonValueKind.Null)
            || item.ValueKind != JsonValueKind.Null && !Enumerable.Range(0, entryCount).Select(Id).Contains(Word(item), StringComparer.Ordinal))
        {
            return SecondVerdict.Unclear;
        }

        if (said.Any(subject => subject != NoneWord))
        {
            return SecondVerdict.Subject;
        }

        return relation switch
        {
            SameWord => SecondVerdict.Same,
            AgainstWord => SecondVerdict.Against,
            _ => SecondVerdict.Clear,
        };
    }

    private static string? Word(JsonElement value) => ReadingJson.Text(value);

    private static string Id(int index) => string.Format(CultureInfo.InvariantCulture, IdFormat, index + 1);
}
