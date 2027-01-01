// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.AboutMe;
using CogiArt.Ratio.Api.Application.Memory;
using CogiArt.Ratio.Api.Application.Orchestration;

namespace CogiArt.Ratio.Api.Application.AboutMe;

/// <summary>
/// Whether the card at the end of a conversation is worth showing: the pre-fill has a value for a field «About me» holds nothing in,
/// or the question about the job was answered while the job is empty, or the one about pastimes while pastimes and subjects are both
/// empty (the model reads them on the click). An answer after which Ratio stops asking does not count.
/// Postal code and street are not looked at, since Ratio never reads the stored ones.
/// </summary>
public static class AboutMeOffer
{
    /// <summary>Postal code and street go with a town: they are suggested only while the house holds no town or the same one.</summary>
    /// <param name="prefill">What the conversation says</param>
    /// <param name="details">What the house holds</param>
    public static AboutMePrefill Fitting(AboutMePrefill prefill, AboutMeDetails details)
    {
        var town = details.Of(AboutMeKind.HomeTown);
        var fits = !details.Unreachable && (town is null || string.Equals(town, prefill.HomeTown, StringComparison.OrdinalIgnoreCase));
        return fits ? prefill : prefill with { PostalCode = null, Street = null };
    }

    /// <summary>For each answered question about job or pastime, the fields that must all be empty for it to count.</summary>
    /// <param name="messages">The messages of the conversation, oldest first</param>
    public static IEnumerable<AboutMeKind[]> Answered(IReadOnlyList<RunMessageView> messages) => Enumerable.Range(0, messages.Count)
        .Where(index => AboutMePrefillReader.Answers(AboutMePrefillReader.Speech(messages[index])) && !StopsAsking(messages, index))
        .SelectMany(index => AboutMePrefillReader.AskedBefore(messages, index)?.Kind switch
        {
            AboutMeKind.Occupation => new AboutMeKind[][] { [AboutMeKind.Occupation] },
            AboutMeKind.Hobby => [[AboutMeKind.Hobby, AboutMeKind.Interest]],
            _ => [],
        });

    private static bool StopsAsking(IReadOnlyList<RunMessageView> messages, int answer) =>
        messages.Skip(answer + 1).FirstOrDefault(message => message.Role == RunMessageRole.Assistant)?.Text
            .Contains(OnboardingQuestions.Stopping, StringComparison.Ordinal) == true;

    /// <summary>Whether the conversation says something for a field the house holds nothing in: a value the code reads, a sentence the
    /// memory pass left to «About me» or an answered question about job or pastime, both of which the model reads on the click.</summary>
    /// <param name="messages">The messages of the conversation, oldest first</param>
    /// <param name="facts">The sentences the memory pass assigned to a field</param>
    /// <param name="left">Those of them left to «About me»</param>
    /// <param name="details">What the house holds</param>
    public static bool Adds(
        IReadOnlyList<RunMessageView> messages, IReadOnlyList<OwnerFactQuote> facts, IReadOnlyList<OwnerFactQuote> left, AboutMeDetails details) =>
        Adds(AboutMePrefillReader.Read(messages, facts), details)
        || (!details.Unreachable
            && (left.Any(fact => AboutOwnerFields.Empty(details, fact.Field)) || Answered(messages).Any(fields => fields.All(kind => details.Of(kind) is null))));

    /// <param name="prefill">What the conversation says</param>
    /// <param name="details">What the house holds</param>
    public static bool Adds(AboutMePrefill prefill, AboutMeDetails details) => !details.Unreachable
        && new (string? Value, AboutMeKind Kind)[]
        {
            (prefill.CallName, AboutMeKind.CallName),
            (prefill.AddressForm, AboutMeKind.AddressForm),
            (prefill.Gender, AboutMeKind.Gender),
            (prefill.HomeTown, AboutMeKind.HomeTown),
            (prefill.Country, AboutMeKind.Country),
        }.Any(field => field.Value is not null && details.Of(field.Kind) is null);
}
