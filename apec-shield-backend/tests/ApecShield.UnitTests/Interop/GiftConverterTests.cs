using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Interop;
using ApecShield.Infrastructure.Interop.Gift;

namespace ApecShield.UnitTests.Interop;

public sealed class GiftConverterTests
{
    private readonly GiftConverter _gift = new();

    [Fact]
    public void RoundTrip_IsLossless_ForEveryTypeGiftCanExpress()
    {
        var questions = InteropSamples.AllExceptOrdering;

        var exported = _gift.Export(questions);
        var parsed = _gift.Parse(exported.Content);

        exported.Skipped.ShouldBe(0);
        parsed.Count.ShouldBe(questions.Count);
        for (var i = 0; i < questions.Count; i++)
        {
            parsed[i].Notes.ShouldBeEmpty();
            InteropSamples.Json(parsed[i].Question!).ShouldBe(InteropSamples.Json(questions[i]), $"question {i}");
        }
    }

    [Fact]
    public void Export_SkipsOrderingAndMultiBlankQuestions()
    {
        var twoBlanks = InteropSamples.Blank with
        {
            Text = RichText.FromPlain("[[b1]] и [[b2]]"),
            AnswerKey = new FillInTheBlanksKey([new BlankKey("b1", ["а"]), new BlankKey("b2", ["б"])]),
        };

        var exported = _gift.Export([InteropSamples.Ordering, twoBlanks, InteropSamples.TrueFalse]);

        exported.Skipped.ShouldBe(2);
        _gift.Parse(exported.Content).Count.ShouldBe(1);
    }

    [Fact]
    public void Parse_StandardMoodleGift_ReportsLosses()
    {
        const string gift = """
            // Тестовый файл
            $CATEGORY: $course$/top/Геология

            ::Q1:: Какой цвет у нефти? {=Чёрный#Верно ~Зелёный#Нет ~%-50%Синий}

            ::Q2:: Земля круглая {T}

            ::Q3:: Сколько будет 2+2? {#4:0}

            ::Q4:: Диапазон {#1..5}

            ::Q5:: Столица Казахстана — {=Астана =Astana} город.

            ::Q6:: Опишите пласт {}

            ::Q7:: Сопоставьте {=Кварц -> минерал =Гранит -> порода = -> лишнее}

            Это описание без ответа
            """;

        var items = _gift.Parse(InteropSamples.Utf8(gift));

        items.Count.ShouldBe(8);
        items[0].Question!.Type.ShouldBe(QuestionType.SingleChoice);
        items[0].Question!.CategoryPath.ShouldBe("Геология");
        items[0].Notes.ShouldContain(InteropCodes.FeedbackDropped);
        items[0].Notes.ShouldContain(InteropCodes.NegativeMarksDropped);
        items[0].Question!.Options!.Count(o => o.IsCorrect).ShouldBe(1);
        items[1].Question!.AnswerKey.ShouldBe(new TrueFalseKey(true));
        items[2].Question!.AnswerKey.ShouldBe(new NumericKey(4, 0));
        items[3].Question!.AnswerKey.ShouldBe(new NumericKey(3, 2));
        items[4].Question!.Type.ShouldBe(QuestionType.FillInTheBlanks);
        items[4].Question!.Text.ShouldBe("Столица Казахстана — [[b1]] город.");
        items[5].Question!.Type.ShouldBe(QuestionType.Essay);
        items[6].Question!.AnswerKey.ShouldBeOfType<MatchingKey>().Pairs.Count.ShouldBe(2);
        items[6].Notes.ShouldContain(InteropCodes.DistractorsDropped);
        items[7].UnsupportedReason.ShouldBe(InteropCodes.NotAQuestion);
    }

    [Fact]
    public void Parse_RejectsInvalidUtf8() =>
        Should.Throw<InteropFormatException>(() => _gift.Parse(new byte[] { 0xC3, 0x28, 0x7B, 0x7D }))
            .Code.ShouldBe(InteropCodes.EncodingInvalid);

    [Fact]
    public void Escapes_RoundTrip()
    {
        const string value = "a~b=c#d{e}f:g\\h\nновая строка";

        GiftSyntax.Unescape(GiftSyntax.Escape(value)).ShouldBe(value);
    }
}
