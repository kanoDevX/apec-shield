using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Interop;
using ApecShield.Infrastructure.Interop.Aiken;
using ApecShield.Infrastructure.Interop.ApecJson;
using ApecShield.Infrastructure.Interop.Moodle;
using ApecShield.Infrastructure.Interop.Qti;

namespace ApecShield.UnitTests.Interop;

public sealed class OtherFormatTests
{
    private static readonly PortableImage Picture = new("схема.png", Convert.FromBase64String(InteropSamples.PngBase64), "Схема");

    [Fact]
    public void ApecJson_RoundTrip_IsLossless_WithImagesInAZip()
    {
        var questions = InteropSamples.AllExceptOrdering.Append(InteropSamples.Ordering)
            .Append(InteropSamples.TrueFalse with { Image = Picture }).ToList();
        var converter = new ApecJsonConverter();

        var exported = converter.Export(questions);
        var parsed = converter.Parse(exported.Content);

        exported.FileExtension.ShouldBe(".asq.zip");
        parsed.Count.ShouldBe(questions.Count);
        for (var i = 0; i < questions.Count; i++)
        {
            parsed[i].Notes.ShouldBeEmpty();
            InteropSamples.Json(parsed[i].Question! with { Image = null }).ShouldBe(InteropSamples.Json(questions[i] with { Image = null }));
        }

        parsed[^1].Question!.Image!.Bytes.ShouldBe(Picture.Bytes);
        parsed[^1].Question!.Image!.AltText.ShouldBe("Схема");
    }

    [Fact]
    public void Aiken_ReadsSingleAndMultipleAnswers_AndReportsBrokenBlocks()
    {
        const string aiken = """
            Что такое ПВО?
            A. Противовыбросовое оборудование
            B) Противовоздушная оборона
            ANSWER: A

            Выберите жидкости:
            A. Нефть
            B. Песок
            C. Вода
            ANSWER: A, C

            Вопрос без ответа
            A. один
            B. два
            """;

        var items = new AikenConverter().Parse(InteropSamples.Utf8(aiken));

        items.Count.ShouldBe(3);
        items[0].Question!.Type.ShouldBe(QuestionType.SingleChoice);
        items[0].Question!.Options!.Select(o => o.IsCorrect).ShouldBe([true, false]);
        items[0].Question!.Options![0].Text.ShouldBe("Противовыбросовое оборудование");
        items[1].Question!.Type.ShouldBe(QuestionType.MultipleChoice);
        items[1].Question!.Options!.Select(o => o.IsCorrect).ShouldBe([true, false, true]);
        items[2].UnsupportedReason.ShouldBe(InteropCodes.ParseError);
        new AikenConverter().CanExport.ShouldBeFalse();
    }

    [Fact]
    public void Qti_RoundTrip_KeepsTypesKeysAndText()
    {
        var questions = InteropSamples.AllExceptOrdering.Append(InteropSamples.Ordering)
            .Append(InteropSamples.TrueFalse with { Image = Picture }).ToList();
        var converter = new Qti21Converter();

        var parsed = converter.Parse(converter.Export(questions).Content);

        parsed.Count.ShouldBe(questions.Count);
        for (var i = 0; i < questions.Count; i++)
        {
            var expected = questions[i];
            var actual = parsed[i].Question.ShouldNotBeNull($"question {i}: {parsed[i].UnsupportedReason}");
            actual.Type.ShouldBe(expected.Type, $"question {i}");
            actual.Points.ShouldBe(expected.Points);
            RichText.ToPlainText(actual.Text).ShouldBe(RichText.ToPlainText(expected.Text), $"question {i}");
            (actual.Options ?? []).Select(o => (RichText.ToPlainText(o.Text), o.IsCorrect))
                .ShouldBe((expected.Options ?? []).Select(o => (RichText.ToPlainText(o.Text), o.IsCorrect)), $"question {i}");
        }

        parsed[2].Question!.AnswerKey.ShouldBe(new TrueFalseKey(false));
        parsed[3].Question!.AnswerKey.ShouldBeOfType<ShortAnswerKey>().Accepted.ShouldBe(["долото", "Долото PDC"]);
        parsed[4].Question!.AnswerKey.ShouldBe(new NumericKey(1500.5m, 0.5m));
        parsed[5].Question!.AnswerKey.ShouldBeOfType<MatchingKey>().Pairs.ShouldBe(((MatchingKey)InteropSamples.Matching.AnswerKey!).Pairs);
        parsed[7].Question!.AnswerKey.ShouldBeOfType<FillInTheBlanksKey>().Blanks.Single().Accepted.ShouldBe(["3000", "3 000"]);
        parsed[^1].Question!.Image!.Bytes.ShouldBe(Picture.Bytes);
    }

    [Theory]
    [InlineData("{1:SHORTANSWER:=нефть}", "[[b1]]")]
    [InlineData("a {:SA:=x~=y} b {2:NUMERICAL:=3.5:0.1}", "a [[b1]] b [[b2]]")]
    [InlineData("без пропусков {не cloze}", null)]
    public void MoodleCloze_Parse(string html, string? text) =>
        MoodleCloze.Parse(html, [])?.Text.ShouldBe(text);
}
