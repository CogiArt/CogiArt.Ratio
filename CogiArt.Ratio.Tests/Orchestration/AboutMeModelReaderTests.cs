// Copyright (c) Heribert Gasparoli. SPDX-License-Identifier: AGPL-3.0-only

using CogiArt.Common.Api.Llm.Providers;
using CogiArt.Ratio.Api.Application.AboutMe;
using CogiArt.Ratio.Api.Application.Orchestration;
using CogiArt.Ratio.Api.Domain.Constants;
using CogiArt.Ratio.Api.Domain.Memory;
using CogiArt.Ratio.Tests.Memory;
using Shouldly;

namespace CogiArt.Ratio.Tests.Orchestration;

/// <summary>
/// The model call that reads the pre-fill for «About me»: exactly what it sends, which answers count in the four languages, and that a
/// model that is slow, fails or answers nonsense gives nothing and is never logged with its content.
/// </summary>
[TestFixture]
public class AboutMeModelReaderTests
{
    private const string NameQuestion = "Wie heisst du mit Vor- und Nachnamen, und wie soll ich dich nennen?";
    private const string TownQuestion = "Wo wohnst du? Postleitzahl, Ort und Land genügen.";
    private static readonly RunMessageView[] Spoken = [Assistant(TownQuestion), Owner("Dreitausendsiebennundneunzig Musterfeld, Schweiz.")];
    private ManualTimerClock _clock = null!;
    private SentenceModel _model = null!;
    private OneModelFactory _models = null!;
    private CapturingLogger<AboutMeModelReader> _logger = null!;
    private AboutMeModelReader _reader = null!;

    [SetUp]
    public void SetUp()
    {
        _clock = new ManualTimerClock();
        _model = new SentenceModel();
        _models = new OneModelFactory(_model.Configured);
        _logger = new CapturingLogger<AboutMeModelReader>();
        _reader = new AboutMeModelReader(_models, _clock, _logger);
    }

    [Test]
    public async Task It_sends_only_what_the_owner_said_and_which_question_it_answers()
    {
        Says(Answer());

        await _reader.ReadAsync(
            [
                Owner("Hallo"), Assistant("RATIO " + NameQuestion),
                new RunMessageView(
                    RunMessageRole.Owner, "x",
                    [new(MessageSegmentKind.Speech, "Mira"), new(MessageSegmentKind.Pasted, "PASTED"), new(MessageSegmentKind.Unclassified, "UNKNOWN")]),
                Assistant("RATIO"), new RunMessageView(RunMessageRole.Owner, "y", [new(MessageSegmentKind.Pasted, "PASTED")]),
            ],
            [], CancellationToken.None);

        var request = _model.Requests.ShouldHaveSingleItem();
        request.Message.ShouldBe("[said] Hallo\n[answer to the question about CallName] Mira");
        request.SystemPrompt.ShouldBe(AboutMeModelTexts.Instructions);
        request.ModelId.ShouldBe(SentenceModel.Id);
        request.MaxTokens.ShouldBe(AboutMeModelLimits.MaxOutputTokens);
        request.ThinkingBudgetTokens.ShouldBe(ThinkingBudgetConstants.Disabled);
        request.ConversationHistory.ShouldBeEmpty();
        request.AvailableFunctions.ShouldBeEmpty();
        _models.Tasks.ShouldBe([RatioLlmTaskKeys.MemoryPass]);
    }

    [Test]
    public async Task A_job_or_pastime_said_after_a_question_of_the_owner_is_marked_as_the_answer()
    {
        Says(Answer());

        await _reader.ReadAsync(
            [
                Assistant("Was machst du beruflich, oder was hast du früher gemacht?"), Owner("Wozu?"), Assistant("Es geht auch ohne."), Owner("Gärtner"),
                Assistant("Gut."), Owner("Ich wandere gern."), Assistant("Gut."), Owner("Ich wohne in Musterfeld."),
            ],
            [new(AboutOwnerField.Occupation, "Gärtner"), new(AboutOwnerField.Hobby, "Ich wandere gern."), new(AboutOwnerField.Town, "Ich wohne in Musterfeld.")],
            CancellationToken.None);

        _model.Requests.ShouldHaveSingleItem().Message.ShouldBe(
            "[answer to the question about Occupation] Wozu?\n[answer to the question about Occupation] Gärtner\n" +
            "[answer to the question about Hobby] Ich wandere gern.\n[said] Ich wohne in Musterfeld.");
    }

    [Test]
    public async Task Without_a_word_of_the_owner_no_model_is_asked()
    {
        (await _reader.ReadAsync([Assistant(TownQuestion)], [], CancellationToken.None)).ShouldBe(AboutMePrefill.Empty);

        _models.Tasks.ShouldBeEmpty();
    }

    [Test]
    public async Task A_very_long_conversation_keeps_the_answers_to_the_questions()
    {
        Says(Answer());
        var chatter = Enumerable.Range(0, 40).Select(_ => Owner(new string('a', 1_000)));

        await _reader.ReadAsync([.. Spoken, .. chatter], [], CancellationToken.None);

        var message = _model.Requests.ShouldHaveSingleItem().Message;
        message.Length.ShouldBeLessThanOrEqualTo(AboutMeModelLimits.MaxInputChars);
        message.ShouldContain("Musterfeld");
    }

    [Test]
    public async Task A_message_that_is_too_long_falls_away_alone()
    {
        Says(Answer());
        var tooLong = new string('a', AboutMeModelLimits.MaxInputChars);

        await _reader.ReadAsync([Owner("before"), .. Spoken, Assistant(NameQuestion), Owner(tooLong), Owner("after")], [], CancellationToken.None);

        _model.Requests.ShouldHaveSingleItem().Message.ShouldBe(
            "[said] before\n[answer to the question about HomeTown] Dreitausendsiebennundneunzig Musterfeld, Schweiz.\n[said] after");
    }

    [TestCase("Dreitausendsiebennundneunzig Musterfeld, Schweiz.", "3097", "Musterfeld", "Schweiz")]
    [TestCase("Three zero nine seven Musterfeld, Switzerland.", "3097", "Musterfeld", "Switzerland")]
    [TestCase("Soixante-quinze mille un Musterville, France.", "75001", "Musterville", "France")]
    [TestCase("Seimilanovecento Mustercampo, Svizzera.", "6900", "Mustercampo", "Svizzera")]
    public async Task A_postal_code_said_in_words_comes_in_digits_in_the_four_languages(string said, string code, string town, string country)
    {
        Says(Answer(postalCode: code, homeTown: town, country: country));

        (await _reader.ReadAsync([Assistant(TownQuestion), Owner(said)], [], CancellationToken.None))
            .ShouldBe(new AboutMePrefill(null, null, null, code, town, country));
    }

    [TestCase("nenn mich bitte Mira")]
    [TestCase("please call me Mira")]
    [TestCase("appelle-moi plutôt Mira")]
    [TestCase("chiamami pure Mira")]
    public async Task The_name_to_be_called_comes_in_the_four_languages(string said)
    {
        Says("```json\n" + Answer(callName: "Mira") + "\n```");

        (await _reader.ReadAsync([Assistant(NameQuestion), Owner(said)], [], CancellationToken.None)).CallName.ShouldBe("Mira");
    }

    [TestCase("")]
    [TestCase("Musterfeld")]
    [TestCase("[]")]
    [TestCase("{}")]
    [TestCase("{\"callName\":null,\"addressForm\":null,\"gender\":null,\"postalCode\":null,\"homeTown\":\"Musterfeld\",\"country\":null,\"occupation\":null,\"hobby\":null,\"interest\":null,\"workPlace\":null,\"street\":\"Musterweg\"}")]
    [TestCase("{\"callName\":null,\"addressForm\":null,\"gender\":null,\"postalCode\":null,\"homeTown\":\"Musterfeld\",\"homeTown\":\"Musterfeld\",\"country\":null,\"occupation\":null,\"hobby\":null,\"interest\":null,\"workPlace\":null}")]
    public async Task An_answer_of_another_shape_gives_nothing(string content)
    {
        Says(content);

        (await _reader.ReadAsync(Spoken, [], CancellationToken.None)).ShouldBe(AboutMePrefill.Empty);
    }

    [Test]
    public async Task A_value_that_is_no_value_of_its_field_falls_away_alone()
    {
        Says("{\"callName\":\"Invented\",\"addressForm\":\"du\",\"gender\":7,\"postalCode\":\"30 97\",\"homeTown\":\"Musterfeld\",\"country\":\"Schweiz 3097\",\"occupation\":null,\"hobby\":null,\"interest\":null,\"workPlace\":null}");

        (await _reader.ReadAsync(Spoken, [], CancellationToken.None)).ShouldBe(new AboutMePrefill(null, null, null, null, "Musterfeld", null));
    }

    [TestCase("123")]
    [TestCase("123456")]
    [TestCase("30097a")]
    public async Task A_postal_code_has_four_or_five_digits(string code)
    {
        Says(Answer(postalCode: code));

        (await _reader.ReadAsync(Spoken, [], CancellationToken.None)).PostalCode.ShouldBeNull();
    }

    [Test]
    public async Task A_model_that_is_too_slow_gives_nothing_and_does_not_hold_the_owner()
    {
        _model.Answer = token =>
        {
            var never = new TaskCompletionSource<LLMProviderResponse>();
            _ = Task.Run(() => _clock.Advance(AboutMeModelLimits.Timeout));
            return never.Task;
        };

        (await _reader.ReadAsync(Spoken, [], CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10))).ShouldBe(AboutMePrefill.Empty);
    }

    [Test]
    public async Task A_failing_cut_or_missing_model_gives_nothing_and_no_word_is_logged()
    {
        _model.Answer = _ => throw new InvalidOperationException("Musterfeld");
        (await _reader.ReadAsync(Spoken, [], CancellationToken.None)).ShouldBe(AboutMePrefill.Empty);
        _model.Answer = _ => Task.FromResult(new LLMProviderResponse { Content = Answer(homeTown: "Musterfeld"), OutputTruncated = true });
        (await _reader.ReadAsync(Spoken, [], CancellationToken.None)).ShouldBe(AboutMePrefill.Empty);
        (await new AboutMeModelReader(new OneModelFactory(null), _clock, _logger).ReadAsync(Spoken, [], CancellationToken.None)).ShouldBe(AboutMePrefill.Empty);

        _logger.Messages.ShouldNotBeEmpty();
        _logger.Messages.ShouldAllBe(entry => !entry.Message.Contains("Musterfeld", StringComparison.Ordinal));
    }

    [Test]
    public async Task The_end_of_the_request_gets_through()
    {
        using var request = new CancellationTokenSource();
        _model.Answer = async token =>
        {
            await request.CancelAsync();
            await Task.Delay(Timeout.InfiniteTimeSpan, token);
            return SentenceModel.Says("never");
        };

        await Should.ThrowAsync<OperationCanceledException>(() => _reader.ReadAsync(Spoken, [], request.Token));
    }

    private const string JobQuestion = "Was machst du beruflich, oder was hast du früher gemacht?";
    private const string PastimeQuestion = "Und womit verbringen Sie Ihre Zeit am liebsten?";
    private const string Retired = "Ich bin pensioniert, früher war ich Gärtner.";

    [TestCase("pensioniert, früher war ich Gärtner", "pensioniert, früher war ich Gärtner")]
    [TestCase("pensioniert,Gärtner", "pensioniert, Gärtner")]
    [TestCase("Gärtner.", "Gärtner")]
    [TestCase("Rentner", null)]
    [TestCase("Rentner, Gärtner", "Gärtner")]
    [TestCase("pensioniert, Florist", "pensioniert")]
    [TestCase("Gärtner 2, pensioniert", "pensioniert")]
    [TestCase("Gärt", null)]
    [TestCase(" , ", null)]
    public async Task A_part_of_the_occupation_counts_only_when_it_stands_in_the_owners_words(string answered, string? expected)
    {
        Says(Answer(occupation: answered));

        (await _reader.ReadAsync([Assistant(JobQuestion), Owner(Retired)], [], CancellationToken.None)).Occupation.ShouldBe(expected);
    }

    [TestCase("pensioniert, früher Gärtner", "pensioniert, früher Gärtner")]
    [TestCase("pensioniert, früher Florist", "pensioniert")]
    [TestCase("pensioniert, früher", "pensioniert")]
    [TestCase("pensioniert, angeblich Gärtner", "pensioniert")]
    public async Task An_earlier_job_may_be_marked_as_one(string answered, string? expected)
    {
        Says(Answer(occupation: answered));

        (await _reader.ReadAsync(
            [Assistant(JobQuestion), Owner("In meiner letzten Tätigkeit war ich Gärtner, heute bin ich pensioniert.")], [], CancellationToken.None))
            .Occupation.ShouldBe(expected);
        AboutMeModelTexts.Instructions.ShouldContain("früher Gärtner");
    }

    [Test]
    public async Task An_earlier_job_alone_is_not_marked_as_one_by_the_model()
    {
        Says(Answer(occupation: "früher Gärtner"));

        (await _reader.ReadAsync([Assistant(JobQuestion), Owner("Ich bin Gärtner.")], [], CancellationToken.None)).Occupation.ShouldBe("Gärtner");
        (await _reader.ReadAsync([Assistant(JobQuestion), Owner("Ich war früher Gärtner.")], [], CancellationToken.None))
            .Occupation.ShouldBe("früher Gärtner");
    }

    [Test]
    public async Task Pastimes_subjects_and_the_work_place_are_read_in_the_owners_words()
    {
        Says(Answer(hobby: "Gärtnern, Wandern", interest: "Astronomie", workPlace: "Musterfeld"));

        var prefill = await _reader.ReadAsync(
            [Assistant(PastimeQuestion), Owner("Gärtnern und Wandern, und ich lese viel über Astronomie. Gearbeitet habe ich in Musterfeld.")],
            [], CancellationToken.None);

        prefill.ShouldBe(AboutMePrefill.Empty with { Hobby = "Gärtnern, Wandern", Interest = "Astronomie", WorkPlace = "Musterfeld" });
    }

    [Test]
    public async Task The_same_words_are_never_both_a_pastime_and_a_subject()
    {
        Says(Answer(hobby: "Gärtnern, Wandern", interest: "wandern"));

        var prefill = await _reader.ReadAsync([Assistant(PastimeQuestion), Owner("Gärtnern und Wandern.")], [], CancellationToken.None);

        prefill.ShouldBe(AboutMePrefill.Empty with { Hobby = "Gärtnern, Wandern" });
    }

    [Test]
    public async Task Only_the_repeated_part_leaves_the_subjects()
    {
        Says(Answer(hobby: "Wandern", interest: "wandern, Astronomie"));

        var prefill = await _reader.ReadAsync([Assistant(PastimeQuestion), Owner("Wandern und Astronomie.")], [], CancellationToken.None);

        prefill.ShouldBe(AboutMePrefill.Empty with { Hobby = "Wandern", Interest = "Astronomie" });
    }

    [Test]
    public async Task A_part_named_twice_counts_once()
    {
        Says(Answer(hobby: "Wandern, wandern"));

        var prefill = await _reader.ReadAsync([Assistant(PastimeQuestion), Owner("Wandern, wandern, immer wandern.")], [], CancellationToken.None);

        prefill.Hobby.ShouldBe("Wandern");
    }

    [Test]
    public async Task A_part_with_a_digit_falls_away_alone()
    {
        Says(Answer(hobby: "3D-Druck, Wandern"));

        var prefill = await _reader.ReadAsync([Assistant(PastimeQuestion), Owner("3D-Druck und Wandern.")], [], CancellationToken.None);

        prefill.Hobby.ShouldBe("Wandern");
    }

    [Test]
    public async Task A_key_the_model_leaves_out_counts_as_null()
    {
        Says("{\"homeTown\":\"Musterfeld\"}");

        (await _reader.ReadAsync(Spoken, [], CancellationToken.None)).ShouldBe(AboutMePrefill.Empty with { HomeTown = "Musterfeld" });
    }

    [Test]
    public async Task A_part_that_no_longer_fits_leaves_the_others()
    {
        var first = new string('a', 40);
        var second = new string('b', 30);
        Says(Answer(hobby: $"{first}, {second}, Wandern"));

        var prefill = await _reader.ReadAsync([Owner($"{first} {second} Wandern")], [], CancellationToken.None);

        prefill.Hobby.ShouldBe($"{first}, Wandern");
    }

    [TestCase(121, 61, 61, 61, false)]
    [TestCase(120, 60, 60, 60, true)]
    public async Task A_value_longer_than_its_field_falls_away(int occupation, int hobby, int interest, int workPlace, bool kept)
    {
        var said = new[] { new string('a', occupation), new string('b', hobby), new string('c', interest), new string('d', workPlace) };
        Says(Answer(occupation: said[0], hobby: said[1], interest: said[2], workPlace: said[3]));

        var prefill = await _reader.ReadAsync([Owner(string.Join(' ', said))], [], CancellationToken.None);

        new[] { prefill.Occupation, prefill.Hobby, prefill.Interest, prefill.WorkPlace }.ShouldAllBe(value => (value != null) == kept);
    }

    [Test]
    public async Task The_answers_to_the_questions_about_job_and_pastime_are_marked()
    {
        Says(Answer());

        await _reader.ReadAsync([Assistant(JobQuestion), Owner("Gärtner"), Assistant(PastimeQuestion), Owner("Wandern")], [], CancellationToken.None);

        _model.Requests.ShouldHaveSingleItem().Message.ShouldBe(
            "[answer to the question about Occupation] Gärtner\n[answer to the question about Hobby] Wandern");
    }

    [Test]
    public void The_model_is_asked_for_the_ten_keys() =>
        new[] { "\"occupation\":null", "\"hobby\":null", "\"interest\":null", "\"workPlace\":null" }
            .ShouldAllBe(key => AboutMeModelTexts.Instructions.Contains(key, StringComparison.Ordinal));

    [Test]
    public void The_model_has_room_for_the_lists_and_is_told_to_keep_parts_short()
    {
        AboutMeModelLimits.MaxOutputTokens.ShouldBe(600);
        AboutMeModelTexts.Instructions.ShouldContain("every part at most a few words");
    }

    private void Says(string content) => _model.Answer = _ => Task.FromResult(SentenceModel.Says(content));

    private static string Answer(
        string? callName = null, string? postalCode = null, string? homeTown = null, string? country = null,
        string? occupation = null, string? hobby = null, string? interest = null, string? workPlace = null) =>
        $"{{\"callName\":{Json(callName)},\"addressForm\":null,\"gender\":null,\"postalCode\":{Json(postalCode)},\"homeTown\":{Json(homeTown)},\"country\":{Json(country)},\"occupation\":{Json(occupation)},\"hobby\":{Json(hobby)},\"interest\":{Json(interest)},\"workPlace\":{Json(workPlace)}}}";

    private static string Json(string? value) => value is null ? "null" : $"\"{value}\"";

    private static RunMessageView Owner(string text) => new(RunMessageRole.Owner, text, [new MessageSegment(MessageSegmentKind.Speech, text)]);

    private static RunMessageView Assistant(string text) => new(RunMessageRole.Assistant, text, []);
}
