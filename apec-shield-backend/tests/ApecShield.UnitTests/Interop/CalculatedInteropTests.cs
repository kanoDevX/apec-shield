using System.Xml.Linq;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Interop;
using ApecShield.Infrastructure.Interop.ApecJson;
using ApecShield.Infrastructure.Interop.Gift;
using ApecShield.Infrastructure.Interop.Moodle;
using ApecShield.Infrastructure.Interop.Qti;
using ApecShield.UnitTests.Calculated;

namespace ApecShield.UnitTests.Interop;

public sealed class CalculatedInteropTests
{
    private static PortableQuestion Pressure(string formula = "0.0981 * rho * h") => new(
        QuestionType.Calculated,
        "<p>Плотность {rho} г/см³, глубина {h} м. Давление?</p>",
        2,
        AnswerKey: CalculatedKeyTests.Hydrostatic(formula),
        TimeLimitSeconds: 120);

    private static string Moodle(string question) => $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><quiz>{question}</quiz>";

    private static ParsedItem ReadMoodle(string answer, string datasets = "", string text = "{a}", string type = "calculated") =>
        new MoodleXmlConverter().Parse(InteropSamples.Utf8(Moodle($"""
            <question type="{type}"><name><text>q</text></name>
              <questiontext format="html"><text><![CDATA[{text}]]></text></questiontext>
              {answer}
              <dataset_definitions>
                <dataset_definition><status><text>private</text></status><name><text>a</text></name>
                  <distribution><text>uniform</text></distribution><minimum><text>1</text></minimum><maximum><text>9</text></maximum>
                  <decimals><text>1</text></decimals></dataset_definition>
                {datasets}
              </dataset_definitions>
            </question>
            """)))[0];

    private static double Evaluate(CalculatedKey key, double rho, double h) =>
        key.Compile().Evaluate(new Dictionary<string, double>(StringComparer.Ordinal) { ["rho"] = rho, ["h"] = h });

    [Fact]
    public void Moodle_RoundTrip_KeepsTheDefinition()
    {
        var question = Pressure("ln(rho) ^ 2 + pi * e - sqrt(h) / max(rho, 1) + round(-h, 1)");
        var exported = new MoodleXmlConverter().Export([question]).Content;
        var xml = XDocument.Load(new MemoryStream(exported));
        var answer = xml.Descendants("answer").Single();
        answer.Element("text")!.Value.ShouldContain("{rho}");
        answer.Element("text")!.Value.ShouldContain("pow(");
        answer.Element("text")!.Value.ShouldContain("log(");
        answer.Element("text")!.Value.ShouldContain("pi()");
        answer.Element("tolerancetype")!.Value.ShouldBe("1");
        xml.Descendants("dataset_item").Count().ShouldBe(20);

        var parsed = new MoodleXmlConverter().Parse(exported).Single();
        parsed.Notes.ShouldBeEmpty();
        var round = parsed.Question!;
        round.Type.ShouldBe(QuestionType.Calculated);
        round.Text.ShouldBe(question.Text);
        var key = round.AnswerKey.ShouldBeOfType<CalculatedKey>();
        var original = (CalculatedKey)question.AnswerKey!;
        // Moodle has no step: a wildcard is drawn with its decimals, so a step of 50 comes back as 1.
        key.Variables.Select(v => (v.Name, v.Min, v.Max, v.Decimals)).ShouldBe(original.Variables.Select(v => (v.Name, v.Min, v.Max, v.Decimals)));
        key.Variables.Select(v => v.Step).ShouldBe([0.01m, 1m]);
        (key.Tolerance, key.AnswerDecimals, key.Unit).ShouldBe((original.Tolerance, original.AnswerDecimals, original.Unit));
        Evaluate(key, 1.25, 2350).ShouldBe(Evaluate(original, 1.25, 2350), 1e-9);
    }

    [Fact]
    public void Moodle_AbsoluteTolerance_AndSignificantFigures()
    {
        var item = ReadMoodle("""
            <answer fraction="100"><text>{a} * 2</text><tolerance>0.5</tolerance><tolerancetype>2</tolerancetype>
              <correctanswerformat>2</correctanswerformat><correctanswerlength>3</correctanswerlength></answer>
            <answer fraction="50"><text>{a}</text><tolerance>0</tolerance></answer>
            """);

        var key = item.Question!.AnswerKey.ShouldBeOfType<CalculatedKey>();
        key.Tolerance.ShouldBe(new CalculatedTolerance(ToleranceType.Absolute, 0.5m));
        key.AnswerDecimals.ShouldBe(3);
        key.Variables.Single().ShouldBe(new CalculatedVariable("a", 1, 9, 0.1m, 1));
        item.Notes.ShouldBe([InteropCodes.SignificantFiguresAsDecimals, InteropCodes.PartialCreditDropped], ignoreOrder: true);
    }

    [Fact]
    public void Moodle_GeometricTolerance_LogUniform_AndTooManyDecimals_AreSimplified()
    {
        var item = ReadMoodle(
            """<answer fraction="100"><text>{a} + {b}</text><tolerance>0.1</tolerance><tolerancetype>3</tolerancetype></answer>""",
            """
            <dataset_definition><name><text>b</text></name><distribution><text>loguniform</text></distribution>
              <minimum><text>5</text></minimum><maximum><text>1</text></maximum><decimals><text>9</text></decimals></dataset_definition>
            """);

        var key = item.Question!.AnswerKey.ShouldBeOfType<CalculatedKey>();
        key.Tolerance.Type.ShouldBe(ToleranceType.Relative);
        key.Variables[1].ShouldBe(new CalculatedVariable("b", 1, 5, 0.000001m, 6));
        item.Notes.ShouldBe([InteropCodes.GeometricToleranceAsRelative, InteropCodes.DistributionSimplified, InteropCodes.DecimalsLimited],
            ignoreOrder: true);
    }

    [Theory]
    [InlineData("""<answer fraction="100"><text>fmod({a}, 2)</text></answer>""", "{a}", "calculated", FormulaErrors.UnknownFunction)]
    [InlineData("""<answer fraction="100"><text>{a} + {z}</text></answer>""", "{a}", "calculated", FormulaErrors.UnknownVariable)]
    [InlineData("""<answer fraction="50"><text>{a}</text></answer>""", "{a}", "calculated", InteropCodes.ParseError)]
    [InlineData("""<answer fraction="100"><text>{a}</text></answer>""", "{a} и {={a}*2}", "calculated", InteropCodes.CalculatedTextFormula)]
    [InlineData("""<answer fraction="100"><text>{a}</text></answer>""", "{a}", "calculatedmulti", InteropCodes.CalculatedMultiNotSupported)]
    public void Moodle_UnconvertibleCalculated_IsReported(string answer, string text, string type, string reason) =>
        ReadMoodle(answer, text: text, type: type).UnsupportedReason.ShouldBe(reason);

    [Theory]
    [InlineData("{a}*{b}", "a*b")]
    [InlineData("log({x}) + log10({x})", "ln(x) + log10(x)")]
    [InlineData("pi() * {r}**2", "pi * r^2")]
    [InlineData("{a}", "a")]
    public void Moodle_FormulaSyntax_IsTranslated(string moodle, string native) =>
        MoodleCalculated.FromMoodle(moodle).ShouldBe(native);

    [Fact]
    public void ApecJson_RoundTrip_KeepsCalculatedAndTheTimeLimit()
    {
        var converter = new ApecJsonConverter();
        var parsed = converter.Parse(converter.Export([Pressure()]).Content).Single();

        parsed.Notes.ShouldBeEmpty();
        InteropSamples.Json(parsed.Question!).ShouldBe(InteropSamples.Json(Pressure()));
        parsed.Question!.TimeLimitSeconds.ShouldBe(120);
    }

    [Fact]
    public void GiftAndQti_SkipCalculatedQuestions()
    {
        var gift = new GiftConverter().Export([Pressure(), InteropSamples.TrueFalse]);
        gift.Skipped.ShouldBe(1);
        new GiftConverter().Parse(gift.Content).Single().Question!.Type.ShouldBe(QuestionType.TrueFalse);

        var qti = new Qti21Converter().Export([Pressure(), InteropSamples.TrueFalse]);
        qti.Skipped.ShouldBe(1);
        new Qti21Converter().Parse(qti.Content).Single().Question!.Type.ShouldBe(QuestionType.TrueFalse);
    }

    [Fact]
    public void Formula_ToText_NativeSyntax_ParsesBackToTheSameValue()
    {
        var formula = Formula.Parse("-x ^ 2 + min(x, 2, e) * pi / 3 - 1.5e-3", ["x"]);
        var text = formula.ToText(FormulaSyntax.Native);
        var values = new Dictionary<string, double>(StringComparer.Ordinal) { ["x"] = 1.7 };
        Formula.Parse(text, ["x"]).Evaluate(values).ShouldBe(formula.Evaluate(values));
    }
}
