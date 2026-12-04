using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Interop;
using ApecShield.Infrastructure.Interop.Moodle;

namespace ApecShield.UnitTests.Interop;

public sealed class MoodleXmlConverterTests
{
    /// <summary>Shaped like a Moodle 4.x question bank export (category records, CDATA, base64 files, tags).</summary>
    public const string Moodle4Sample = $$"""
        <?xml version="1.0" encoding="UTF-8"?>
        <quiz>
          <question type="category">
            <category><text>$course$/top/По умолчанию для ПТ-21/Бурение/Скважины</text></category>
            <info format="moodle_auto_format"><text></text></info>
            <idnumber></idnumber>
          </question>
          <question type="multichoice">
            <name><text>Схема ПВО</text></name>
            <questiontext format="html">
              <text><![CDATA[<p>Что изображено на схеме?</p><p><img src="@@PLUGINFILE@@/%D1%81%D1%85%D0%B5%D0%BC%D0%B0.png" alt="Схема" width="1" height="1"></p>]]></text>
              <file name="схема.png" path="/" encoding="base64">{{InteropSamples.PngBase64}}</file>
            </questiontext>
            <generalfeedback format="html"><text><![CDATA[<p>Превентор закрывает устье.</p>]]></text></generalfeedback>
            <defaultgrade>2.0000000</defaultgrade>
            <penalty>0.3333333</penalty>
            <hidden>0</hidden>
            <idnumber></idnumber>
            <single>true</single>
            <shuffleanswers>true</shuffleanswers>
            <answernumbering>abc</answernumbering>
            <showstandardinstruction>0</showstandardinstruction>
            <correctfeedback format="html"><text>Ваш ответ верный.</text></correctfeedback>
            <answer fraction="100" format="html"><text><![CDATA[<p>Превентор</p>]]></text><feedback format="html"><text>Да</text></feedback></answer>
            <answer fraction="0" format="html"><text><![CDATA[<p>Насос</p>]]></text><feedback format="html"><text></text></feedback></answer>
            <tags><tag><text>ПВО</text></tag><tag><text>безопасность</text></tag></tags>
          </question>
          <question type="truefalse">
            <name><text>Плотность</text></name>
            <questiontext format="moodle_auto_format"><text>Нефть легче воды.</text></questiontext>
            <defaultgrade>1</defaultgrade>
            <answer fraction="100" format="moodle_auto_format"><text>true</text><feedback><text></text></feedback></answer>
            <answer fraction="0" format="moodle_auto_format"><text>false</text><feedback><text></text></feedback></answer>
          </question>
          <question type="shortanswer">
            <name><text>Инструмент</text></name>
            <questiontext format="html"><text><![CDATA[<p>Чем разрушают породу?</p>]]></text></questiontext>
            <defaultgrade>1</defaultgrade>
            <usecase>0</usecase>
            <answer fraction="100" format="moodle_auto_format"><text>долото</text></answer>
            <answer fraction="100" format="moodle_auto_format"><text>долото*</text></answer>
            <answer fraction="50" format="moodle_auto_format"><text>бур</text></answer>
          </question>
          <question type="numerical">
            <name><text>g</text></name>
            <questiontext format="html"><text>Ускорение свободного падения?</text></questiontext>
            <defaultgrade>1.3</defaultgrade>
            <answer fraction="100" format="moodle_auto_format"><text>9.81</text><feedback><text></text></feedback><tolerance>0.01</tolerance></answer>
            <units><unit><multiplier>1</multiplier><unit_name>м/с²</unit_name></unit></units>
          </question>
          <question type="matching">
            <name><text>Сопоставление</text></name>
            <questiontext format="html"><text>Сопоставьте</text></questiontext>
            <defaultgrade>3</defaultgrade>
            <subquestion format="html"><text><![CDATA[<p>Кварц</p>]]></text><answer><text>минерал</text></answer></subquestion>
            <subquestion format="html"><text><![CDATA[<p>Гранит</p>]]></text><answer><text>порода</text></answer></subquestion>
            <subquestion format="html"><text></text><answer><text>лишнее</text></answer></subquestion>
          </question>
          <question type="essay">
            <name><text>Эссе</text></name>
            <questiontext format="html"><text>Опишите бурение.</text></questiontext>
            <defaultgrade>10</defaultgrade>
            <responseformat>editor</responseformat>
            <maxwordenabled>1</maxwordenabled>
            <maxwordlimit>250</maxwordlimit>
            <graderinfo format="html"><text><![CDATA[<p>Этапы и оборудование.</p>]]></text></graderinfo>
          </question>
          <question type="cloze">
            <name><text>Пропуски</text></name>
            <questiontext format="html"><text><![CDATA[<p>Нефть {1:SHORTANSWER:=легче~%50%тяжелее} воды и {1:MULTICHOICE:=горит~не горит}.</p>]]></text></questiontext>
          </question>
          <question type="multichoice">
            <name><text>Несколько</text></name>
            <questiontext format="html"><text>Выберите жидкости</text></questiontext>
            <single>false</single>
            <answer fraction="50"><text>Нефть</text></answer>
            <answer fraction="50"><text>Вода</text></answer>
            <answer fraction="-100"><text>Песок</text></answer>
          </question>
          <question type="calculated">
            <name><text>Давление</text></name>
            <questiontext format="html"><text><![CDATA[<p>Плотность {rho} г/см³, глубина {h} м. Давление?</p>]]></text></questiontext>
            <defaultgrade>2.0000000</defaultgrade>
            <synchronize>0</synchronize>
            <single>0</single>
            <answer fraction="100">
              <text>0.0981*{rho}*{h}</text>
              <tolerance>0.01</tolerance>
              <tolerancetype>1</tolerancetype>
              <correctanswerformat>1</correctanswerformat>
              <correctanswerlength>2</correctanswerlength>
              <feedback format="html"><text></text></feedback>
            </answer>
            <units><unit><multiplier>1</multiplier><unit_name>бар</unit_name></unit></units>
            <dataset_definitions>
              <dataset_definition>
                <status><text>private</text></status><name><text>rho</text></name><type>calculated</type>
                <distribution><text>uniform</text></distribution>
                <minimum><text>1.05</text></minimum><maximum><text>1.4</text></maximum><decimals><text>2</text></decimals>
                <itemcount>1</itemcount>
                <dataset_items><dataset_item><number>1</number><value>1.2</value></dataset_item></dataset_items>
                <number_of_items>1</number_of_items>
              </dataset_definition>
              <dataset_definition>
                <status><text>shared</text></status><name><text>h</text></name><type>calculated</type>
                <distribution><text>uniform</text></distribution>
                <minimum><text>1000</text></minimum><maximum><text>3000</text></maximum><decimals><text>0</text></decimals>
                <itemcount>1</itemcount>
                <dataset_items><dataset_item><number>1</number><value>2000</value></dataset_item></dataset_items>
                <number_of_items>1</number_of_items>
              </dataset_definition>
            </dataset_definitions>
          </question>
          <question type="description">
            <name><text>Инструкция</text></name>
            <questiontext format="html"><text>Прочитайте внимательно.</text></questiontext>
          </question>
          <question type="ddwtos">
            <name><text>Перетаскивание</text></name>
            <questiontext format="html"><text>[[1]]</text></questiontext>
          </question>
        </quiz>
        """;

    private readonly MoodleXmlConverter _moodle = new();

    [Fact]
    public void Moodle4Sample_PreviewReport()
    {
        var items = _moodle.Parse(InteropSamples.Utf8(Moodle4Sample));

        items.Count.ShouldBe(11);
        items.Take(9).ShouldAllBe(i => i.Question != null && i.Question.CategoryPath == "Бурение/Скважины");

        var choice = items[0].Question!;
        choice.Type.ShouldBe(QuestionType.SingleChoice);
        choice.Title.ShouldBe("Схема ПВО");
        choice.Points.ShouldBe(2m);
        choice.Text.ShouldBe("<p>Что изображено на схеме?</p>");
        choice.Image!.FileName.ShouldBe("схема.png");
        choice.Image.AltText.ShouldBe("Схема");
        choice.Image.Bytes.ShouldBe(Convert.FromBase64String(InteropSamples.PngBase64));
        choice.Explanation.ShouldBe("<p>Превентор закрывает устье.</p>");
        choice.Tags.ShouldBe(["ПВО", "безопасность"]);
        choice.Options!.Select(o => o.IsCorrect).ShouldBe([true, false]);
        items[0].Notes.ShouldBe([InteropCodes.FeedbackDropped]);

        items[1].Question!.AnswerKey.ShouldBe(new TrueFalseKey(true));
        items[1].Question!.Text.ShouldBe("Нефть легче воды.");

        var shortAnswer = items[2].Question!.AnswerKey.ShouldBeOfType<ShortAnswerKey>();
        shortAnswer.Accepted.ShouldBe(["долото"]);
        items[2].Notes.ShouldContain(InteropCodes.WildcardNotSupported);
        items[2].Notes.ShouldContain(InteropCodes.PartialCreditDropped);

        items[3].Question!.AnswerKey.ShouldBe(new NumericKey(9.81m, 0.01m, "м/с²"));
        items[3].Question!.Points.ShouldBe(1.3m);

        var matching = items[4].Question!.AnswerKey.ShouldBeOfType<MatchingKey>();
        matching.Pairs.Select(p => (p.Left, p.Right)).ShouldBe([("Кварц", "минерал"), ("Гранит", "порода")]);
        items[4].Notes.ShouldBe([InteropCodes.DistractorsDropped]);

        items[5].Question!.AnswerKey.ShouldBe(new EssayKey(250, "<p>Этапы и оборудование.</p>"));

        var cloze = items[6].Question!;
        cloze.Type.ShouldBe(QuestionType.FillInTheBlanks);
        cloze.Text.ShouldBe("<p>Нефть [[b1]] воды и [[b2]].</p>");
        var blanks = cloze.AnswerKey.ShouldBeOfType<FillInTheBlanksKey>().Blanks;
        blanks.Select(b => b.Accepted.Single()).ShouldBe(["легче", "горит"]);
        items[6].Notes.ShouldContain(InteropCodes.PartialCreditDropped);
        items[6].Notes.ShouldContain(InteropCodes.EmbeddedChoiceAsText);

        items[7].Question!.Type.ShouldBe(QuestionType.MultipleChoice);
        items[7].Question!.Options!.Select(o => o.IsCorrect).ShouldBe([true, true, false]);
        items[7].Notes.ShouldContain(InteropCodes.NegativeMarksDropped);

        CalculatedIsConverted(items[8]);

        items[9].UnsupportedReason.ShouldBe(InteropCodes.NotAQuestion);
        items[10].UnsupportedReason.ShouldBe(InteropCodes.TypeNotSupported);
    }

    private static void CalculatedIsConverted(ParsedItem item)
    {
        var calculated = item.Question!;
        calculated.Type.ShouldBe(QuestionType.Calculated);
        calculated.Text.ShouldBe("<p>Плотность {rho} г/см³, глубина {h} м. Давление?</p>");
        calculated.Points.ShouldBe(2m);
        var key = calculated.AnswerKey.ShouldBeOfType<CalculatedKey>();
        key.Formula.ShouldBe("0.0981*rho*h");
        key.Variables.ShouldBe([new CalculatedVariable("rho", 1.05m, 1.4m, 0.01m, 2), new CalculatedVariable("h", 1000, 3000, 1, 0)]);
        key.Tolerance.ShouldBe(new CalculatedTolerance(ToleranceType.Relative, 0.01m));
        (key.AnswerDecimals, key.Unit).ShouldBe((2, "бар"));
        item.Notes.ShouldBe([InteropCodes.SharedDatasetAsPrivate]);
    }

    [Fact]
    public void RoundTrip_KeepsContentMoodleCanHold()
    {
        // Moodle has no difficulty, and its question name always exists.
        PortableQuestion[] questions =
        [
            InteropSamples.Single, InteropSamples.TrueFalse, InteropSamples.Numeric, InteropSamples.Matching,
            InteropSamples.Essay, InteropSamples.Blank, InteropSamples.Html, InteropSamples.Ordering,
            InteropSamples.TrueFalse with { Image = new PortableImage("схема.png", Convert.FromBase64String(InteropSamples.PngBase64), "Схема") },
        ];

        var parsed = _moodle.Parse(_moodle.Export(questions).Content);

        parsed.Count.ShouldBe(questions.Length);
        for (var i = 0; i < questions.Length; i++)
        {
            parsed[i].Notes.ShouldBeEmpty();
            var expected = questions[i] with { Difficulty = Difficulty.Medium, Title = null };
            var actual = parsed[i].Question! with { Title = null };
            InteropSamples.Json(actual with { Image = null }).ShouldBe(InteropSamples.Json(expected with { Image = null }), $"question {i}");
            actual.Image?.Bytes.ShouldBe(expected.Image!.Bytes);
        }
    }

    [Theory]
    [InlineData("$course$/top/Бурение", "Бурение")]
    [InlineData("$system$/top/Default for System/A/B", "A/B")]
    [InlineData("$course$/top", null)]
    [InlineData("$course$/top/A//B/C", "A-B/C")]
    public void CategoryPath_DropsContextTopAndDefault(string raw, string? expected) =>
        MoodleXmlConverter.CategoryPath(raw).ShouldBe(expected);

    [Fact]
    public void NotAQuiz_IsRejected() =>
        Should.Throw<InteropFormatException>(() => _moodle.Parse(InteropSamples.Utf8("<html><body/></html>")))
            .Code.ShouldBe(InteropCodes.FileInvalid);
}
