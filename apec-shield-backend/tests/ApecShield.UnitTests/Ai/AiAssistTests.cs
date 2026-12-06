using System.Text.Json;
using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Ai.Results;

namespace ApecShield.UnitTests.Ai;

/// <summary>Backend prompt 15: PII scrubbing of essays, quota units and the validation of the new AI results.</summary>
public sealed class AiAssistTests
{
    private static readonly string[] People = ["Айгерім Нұрланқызы", "a.nurlankyzy", "Иван Петров", "ivan.petrov7"];

    [Fact]
    public void EssayScrubber_RemovesNamesLoginsEmailsPhonesIinsAndLinks()
    {
        const string essay = "Меня зовут Айгерім Нұрланқызы (логин a.nurlankyzy), спросите у Айгеріма или Петрова. "
            + "Почта aigerim.n@mail.kz, телефон +7 (701) 123-45-67, ИИН 990101300123, сайт https://example.com/me. "
            + "Пористость — доля пор в объёме породы.";

        var scrubbed = EssayPiiScrubber.Scrub(essay, EssayPiiScrubber.NamePattern(People));

        foreach (var secret in new[] { "Айгерім", "Нұрланқызы", "nurlankyzy", "Петров", "aigerim.n@mail.kz", "701", "990101300123", "example.com" })
        {
            scrubbed.ShouldNotContain(secret, Case.Insensitive);
        }

        scrubbed.ShouldContain(EssayPiiScrubber.Name);
        scrubbed.ShouldContain(EssayPiiScrubber.Email);
        scrubbed.ShouldContain(EssayPiiScrubber.Phone);
        scrubbed.ShouldContain(EssayPiiScrubber.Iin);
        scrubbed.ShouldContain(EssayPiiScrubber.Url);
        scrubbed.ShouldContain("Пористость — доля пор в объёме породы.", Case.Sensitive, "the essay itself is kept");
    }

    [Fact]
    public void EssayScrubber_KeepsNumbersOfTheAnswer_AndCapsTheLength()
    {
        var scrubbed = EssayPiiScrubber.Scrub("Давление 25 МПа при глубине 2500 м, k = 0.15.", EssayPiiScrubber.NamePattern([]));
        scrubbed.ShouldBe("Давление 25 МПа при глубине 2500 м, k = 0.15.");
        EssayPiiScrubber.Scrub(new string('а', 6000), null).Length.ShouldBe(EssayPiiScrubber.MaxLength);
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(10, 1)]
    [InlineData(11, 2)]
    [InlineData(50, 5)]
    public void QuestionUnits_AreOnePerStartedTen(int questions, int units) => AiUnits.Questions(questions).ShouldBe(units);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(5, 1)]
    [InlineData(6, 2)]
    [InlineData(100, 20)]
    public void EssayUnits_AreOnePerStartedFive(int essays, int units) => AiUnits.Essays(essays).ShouldBe(units);

    [Theory]
    [InlineData("3.3", "5", "3.5")]
    [InlineData("3.2", "5", "3")]
    [InlineData("-1", "5", "0")]
    [InlineData("7", "5", "5")]
    public void SuggestedPoints_AreClampedAndRoundedToHalfPoints(string points, string max, string expected) =>
        AiAssistResults.Points(Dec(points), Dec(max)).ShouldBe(Dec(expected));

    private static decimal Dec(string value) => decimal.Parse(value, System.Globalization.CultureInfo.InvariantCulture);

    [Fact]
    public void CalculatedProposal_NeedsAValidKey_AndEveryVariableInTheText()
    {
        var key = JsonSerializer.SerializeToElement<AnswerKey>(new CalculatedKey(
            [new CalculatedVariable("m", 1, 10, 1, 0), new CalculatedVariable("v", 2, 5, 1, 0)], "m / v",
            new CalculatedTolerance(ToleranceType.Absolute, 0.01m)), DomainJson.Options);

        AiAssistResults.CalculatedKeyOf(new CalculatedProposal("Плотность: масса {m} кг, объём {v} м³.", key)).ShouldNotBeNull();
        AiAssistResults.CalculatedKeyOf(new CalculatedProposal("Плотность: масса {m} кг.", key)).ShouldBeNull("{v} is missing");
        var numeric = JsonSerializer.SerializeToElement<AnswerKey>(new NumericKey(1), DomainJson.Options);
        AiAssistResults.CalculatedKeyOf(new CalculatedProposal("{m}", numeric)).ShouldBeNull("not a calculated key");
    }

    [Fact]
    public void Translation_TakesOnlyText_ScoringStaysThatOfTheOriginal()
    {
        var original = Original(new QuestionContent(QuestionType.SingleChoice, "Porosity is?", 2,
            Options: [new OptionDraft("Pore fraction", true), new OptionDraft("Mass", false)]));
        var translated = new DraftQuestion("q_1", QuestionType.MultipleChoice, "Пористость — это?", 9, Difficulty.Hard, "AiSuggested", 0.9,
            [new DraftOption("Доля пор", false), new DraftOption("Масса", true)]);

        var merged = TranslationMerge.Merge(translated, original);

        merged.Type.ShouldBe(QuestionType.SingleChoice);
        merged.Points.ShouldBe(2);
        merged.Text.ShouldBe("Пористость — это?");
        merged.Options!.Select(o => (o.Text, o.IsCorrect)).ShouldBe([("Доля пор", true), ("Масса", false)]);
        merged.Warnings.ShouldBeNull();

        var missing = TranslationMerge.Merge(translated with { Options = [new DraftOption("Доля пор", true)] }, original);
        missing.Options!.Select(o => o.Text).ShouldBe(["Pore fraction", "Mass"]);
        missing.Warnings.ShouldNotBeNull().ShouldContain(TranslationMerge.OptionsNotTranslated);
    }

    [Fact]
    public void Translation_KeepsTextlessKeys_AndCalculatedPlaceholders()
    {
        var numeric = Original(new QuestionContent(QuestionType.Numeric, "g?", 1, AnswerKey: new NumericKey(9.81m, 0.01m)));
        var changedKey = JsonSerializer.SerializeToElement<AnswerKey>(new NumericKey(1), DomainJson.Options);
        var merged = TranslationMerge.Merge(Draft(QuestionType.Numeric, "g = ?", changedKey), numeric);
        merged.AnswerKey!.Value.GetProperty("value").GetDecimal().ShouldBe(9.81m, "a translation never changes the answer");

        var calculated = Original(new QuestionContent(QuestionType.Calculated, "Mass {m}?", 1, AnswerKey: new CalculatedKey(
            [new CalculatedVariable("m", 1, 10, 1, 0)], "m * 2", new CalculatedTolerance(ToleranceType.Absolute, 0))));
        var broken = TranslationMerge.Merge(Draft(QuestionType.Calculated, "Масса {масса}?", null), calculated);
        broken.Text.ShouldBe("Mass {m}?");
        broken.Warnings.ShouldNotBeNull().ShouldContain(TranslationMerge.PlaceholdersMissing);
    }

    [Fact]
    public void Draft_RejectsLongSourceQuotes_AndDuplicateRefs()
    {
        static JsonElement Result(string quote, string secondRef) => JsonSerializer.SerializeToElement(new
        {
            questions = new[]
            {
                new { clientRef = "g1", type = "TrueFalse", text = "Porosity can exceed 100%.", points = 1, difficulty = "Easy",
                    answerSource = "AiSuggested", confidence = 0.8, sourceQuote = quote, bloomLevel = "Remember" },
                new { clientRef = secondRef, type = "TrueFalse", text = "Shale is permeable.", points = 1, difficulty = "Easy",
                    answerSource = "AiSuggested", confidence = 0.8, sourceQuote = "short", bloomLevel = "Understand" },
            },
        });

        AiResultParser.ParseDraft(Result("Porosity is the fraction of pore volume.", "g2")).ShouldNotBeNull()
            .Questions[0].SourceQuote.ShouldBe("Porosity is the fraction of pore volume.");
        AiResultParser.ParseDraft(Result(new string('x', 301), "g2")).ShouldBeNull();
        AiResultParser.ParseDraft(Result("ok", "g1")).ShouldBeNull();
    }

    private static DraftQuestion Draft(QuestionType type, string text, JsonElement? key) =>
        new("q_1", type, text, 1, Difficulty.Medium, "Marked", 0.9, AnswerKey: key);

    private static Question Original(QuestionContent content)
    {
        var now = DateTimeOffset.UtcNow;
        var test = Test.Create(Guid.NewGuid(), new TestSettings("T", ContentLanguage.En, 30, now, now.AddDays(1)));
        return test.AddQuestion(content);
    }
}
