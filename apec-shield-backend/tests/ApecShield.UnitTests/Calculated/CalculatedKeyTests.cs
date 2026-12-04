using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.UnitTests.Calculated;

public sealed class CalculatedKeyTests
{
    /// <summary>The spec §5 example: hydrostatic pressure in bar.</summary>
    public static CalculatedKey Hydrostatic(string formula = "0.0981 * rho * h", ToleranceType type = ToleranceType.Relative,
        decimal tolerance = 0.01m) => new(
        [new CalculatedVariable("rho", 1.05m, 1.40m, 0.01m, 2), new CalculatedVariable("h", 1000, 3000, 50, 0)],
        formula, new CalculatedTolerance(type, tolerance), AnswerDecimals: 2, Unit: "bar");

    [Fact]
    public void SpecExample_IsValid_AndRoundTripsThroughJson()
    {
        var key = Hydrostatic();
        key.Validate(QuestionType.Calculated).ShouldBeNull();
        key.Validate(QuestionType.Numeric).ShouldBe("KEY_TYPE_MISMATCH");

        var json = DomainJson.Serialize<AnswerKey>(key);
        json.ShouldContain("\"type\":\"calculated\"");
        json.ShouldContain("\"Relative\"");
        var back = DomainJson.Deserialize<AnswerKey>(json).ShouldBeOfType<CalculatedKey>();
        back.Formula.ShouldBe(key.Formula);
        back.Variables.ShouldBe(key.Variables);
        back.Tolerance.ShouldBe(key.Tolerance);

        DomainJson.Deserialize<AnswerKey>("""
            {"type":"calculated","variables":[{"name":"rho","min":1.05,"max":1.40,"step":0.01,"decimals":2},{"name":"h","min":1000,"max":3000,"step":50,"decimals":0}],"formula":"0.0981 * rho * h","tolerance":{"type":"relative","value":0.01},"unit":"bar"}
            """).ShouldBeOfType<CalculatedKey>().Validate(QuestionType.Calculated).ShouldBeNull();
    }

    public static TheoryData<CalculatedKey, string> InvalidKeys() => new()
    {
        { Hydrostatic() with { Variables = [] }, "CALC_VARIABLES_COUNT" },
        { Hydrostatic() with { Variables = null! }, "CALC_VARIABLES_COUNT" },
        { Hydrostatic() with { Variables = Enumerable.Range(0, 9).Select(i => new CalculatedVariable($"v{i}", 0, 1, 1, 0)).ToList() }, "CALC_VARIABLES_COUNT" },
        { Hydrostatic() with { Variables = [null!] }, "CALC_VARIABLE_INVALID" },
        { Hydrostatic() with { Variables = [new("1x", 0, 1, 1, 0)] }, "CALC_VARIABLE_NAME_INVALID" },
        { Hydrostatic() with { Variables = [new("abcdefghijklmnopq", 0, 1, 1, 0)] }, "CALC_VARIABLE_NAME_INVALID" },
        { Hydrostatic() with { Variables = [new("Pi", 0, 1, 1, 0)] }, "CALC_VARIABLE_NAME_INVALID" },
        { Hydrostatic() with { Variables = [new("sqrt", 0, 1, 1, 0)] }, "CALC_VARIABLE_NAME_INVALID" },
        { Hydrostatic() with { Variables = [new(null!, 0, 1, 1, 0)] }, "CALC_VARIABLE_NAME_INVALID" },
        { Hydrostatic() with { Variables = [new("a", 2, 1, 1, 0)] }, "CALC_VARIABLE_RANGE_INVALID" },
        { Hydrostatic() with { Variables = [new("a", 0, 1, 0, 0)] }, "CALC_VARIABLE_RANGE_INVALID" },
        { Hydrostatic() with { Variables = [new("a", 0, 2_000_000_000_000m, 1, 0)] }, "CALC_VARIABLE_RANGE_INVALID" },
        { Hydrostatic() with { Variables = [new("a", -2_000_000_000_000m, 0, 1, 0)] }, "CALC_VARIABLE_RANGE_INVALID" },
        { Hydrostatic() with { Variables = [new("a", 0, 1001, 0.000001m, 0)] }, "CALC_VARIABLE_RANGE_INVALID" },
        { Hydrostatic() with { Variables = [new("a", 0, 1, 1, 7)] }, "CALC_VARIABLE_DECIMALS_INVALID" },
        { Hydrostatic() with { Variables = [new("a", 0, 1, 1, -1)] }, "CALC_VARIABLE_DECIMALS_INVALID" },
        { Hydrostatic() with { Variables = [new("a", 0, 1, 1, 0, new string('u', 21))] }, "CALC_UNIT_INVALID" },
        { Hydrostatic() with { Variables = [new("a", 0, 1, 1, 0), new("a", 0, 1, 1, 0)] }, "CALC_VARIABLE_DUPLICATE" },
        { Hydrostatic() with { Tolerance = null! }, "CALC_TOLERANCE_INVALID" },
        { Hydrostatic(tolerance: -1), "CALC_TOLERANCE_INVALID" },
        { Hydrostatic(tolerance: 1.5m), "CALC_TOLERANCE_INVALID" },
        { Hydrostatic(type: ToleranceType.Absolute, tolerance: 2_000_000_000_000m), "CALC_TOLERANCE_INVALID" },
        { Hydrostatic() with { Tolerance = new CalculatedTolerance((ToleranceType)5, 1) }, "CALC_TOLERANCE_INVALID" },
        { Hydrostatic() with { AnswerDecimals = 11 }, "CALC_ANSWER_DECIMALS_INVALID" },
        { Hydrostatic() with { AnswerDecimals = -1 }, "CALC_ANSWER_DECIMALS_INVALID" },
        { Hydrostatic() with { Unit = new string('u', 21) }, "CALC_UNIT_INVALID" },
        { Hydrostatic() with { SharedVariableGroup = "well 1" }, "CALC_GROUP_INVALID" },
        { Hydrostatic("rho * depth"), FormulaErrors.UnknownVariable },
        { Hydrostatic(""), FormulaErrors.Empty },
    };

    [Theory]
    [MemberData(nameof(InvalidKeys))]
    public void InvalidKeys_ReportTheirCode(CalculatedKey key, string code) =>
        key.Validate(QuestionType.Calculated).ShouldBe(code);

    [Fact]
    public void FormulaProblem_HasThePosition()
    {
        var problem = Hydrostatic("0.0981 * rho * depth").FormulaProblem().ShouldNotBeNull();
        problem.Code.ShouldBe(FormulaErrors.UnknownVariable);
        problem.Position.ShouldBe(15);
        Hydrostatic().FormulaProblem().ShouldBeNull();
        (Hydrostatic() with { SharedVariableGroup = "well-1" }).Validate(QuestionType.Calculated).ShouldBeNull();
        (Hydrostatic() with { Unit = null, Variables = [new("rho", 1, 2, 0.1m, 1, "г/см³"), new("h", 1, 2, 1, 0)] })
            .Validate(QuestionType.Calculated).ShouldBeNull();
        (Hydrostatic() with { Variables = null! }).FormulaProblem()!.Code.ShouldBe(FormulaErrors.UnknownVariable);
        (Hydrostatic() with { Variables = [null!] }).FormulaProblem()!.Code.ShouldBe(FormulaErrors.UnknownVariable);
        new CalculatedAnswer("1").QuestionType.ShouldBe(QuestionType.Calculated);
    }

    [Theory]
    [InlineData(ToleranceType.Relative, 0.01, 100, 100.99, true)]
    [InlineData(ToleranceType.Relative, 0.01, 100, 101.01, false)]
    [InlineData(ToleranceType.Relative, 0.01, -100, -99.01, true)]
    [InlineData(ToleranceType.Absolute, 0.5, 10, 10.5, true)]
    [InlineData(ToleranceType.Absolute, 0.5, 10, 9.4, false)]
    [InlineData(ToleranceType.Absolute, 0, 0.1, 0.30000000000000004 - 0.2, true)]
    [InlineData(ToleranceType.Absolute, 0, 12.3456, 12.35, true)]
    [InlineData(ToleranceType.Absolute, 0, 12.3456, 12.34, false)]
    [InlineData(ToleranceType.Absolute, 1, double.NaN, 1, false)]
    [InlineData(ToleranceType.Absolute, 1, 1, double.PositiveInfinity, false)]
    public void Accepts_UsesToleranceOrTheRoundedAnswer(ToleranceType type, double tolerance, double expected, double answer, bool accepted) =>
        Hydrostatic(type: type, tolerance: (decimal)tolerance).Accepts(answer, expected).ShouldBe(accepted);

    [Theory]
    [InlineData("235,44", 235.44)]
    [InlineData("235.44", 235.44)]
    [InlineData(" 1 235,5 ", 1235.5)]
    [InlineData("1 235", 1235)]
    [InlineData("1 235", 1235)]
    [InlineData("−3,5", -3.5)]
    [InlineData("+7", 7)]
    [InlineData(".5", 0.5)]
    [InlineData("5.", 5)]
    [InlineData("2,5e3", 2500)]
    [InlineData("1E-2", 0.01)]
    public void StudentNumbers_AcceptCommaOrPoint(string text, double expected)
    {
        CalculatedText.TryParseAnswer(text, out var value).ShouldBeTrue();
        value.ShouldBe(expected, 1e-12);
        new CalculatedAnswer(text).ValidateShape().ShouldBeNull();
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("1,234.5")]
    [InlineData("abc")]
    [InlineData("NaN")]
    [InlineData("Infinity")]
    [InlineData("1e999")]
    [InlineData("0x10")]
    [InlineData("1/2")]
    [InlineData("12345678901234567890123456789012345678901")]
    public void InvalidStudentNumbers_AreRejected(string? text)
    {
        CalculatedText.TryParseAnswer(text, out _).ShouldBeFalse();
        if (text is not null)
        {
            new CalculatedAnswer(text).ValidateShape().ShouldBe("ANSWER_NUMBER_INVALID");
        }
    }

    [Fact]
    public void Substitute_FormatsValuesInTheTestLanguage()
    {
        var key = Hydrostatic();
        var values = new Dictionary<string, decimal>(StringComparer.Ordinal) { ["rho"] = 1.2m, ["h"] = 2350 };
        const string text = "<p>ρ = {rho} г/см³, h = {h} м, {unknown} и {not a var}</p>";

        CalculatedText.Substitute(text, key, values, ContentLanguage.Ru).ShouldBe("<p>ρ = 1,20 г/см³, h = 2350 м, {unknown} и {not a var}</p>");
        CalculatedText.Substitute(text, key, values, ContentLanguage.Kk).ShouldStartWith("<p>ρ = 1,20");
        CalculatedText.Substitute(text, key, values, ContentLanguage.En).ShouldStartWith("<p>ρ = 1.20");
        CalculatedText.Substitute("{rho}", key, new Dictionary<string, decimal>(StringComparer.Ordinal), ContentLanguage.Ru).ShouldBe("{rho}");
        CalculatedText.Substitute("{x}", key with { Variables = [new("x", -5, -1, 1, 1)] },
            new Dictionary<string, decimal>(StringComparer.Ordinal) { ["x"] = -2.5m }, ContentLanguage.Ru).ShouldBe("-2,5");
    }

    [Fact]
    public void FormatAnswer_RoundsHalfAwayFromZero()
    {
        CalculatedText.FormatAnswer(235.4451, 2, ContentLanguage.Ru).ShouldBe("235,45");
        CalculatedText.FormatAnswer(-0.5, 0, ContentLanguage.En).ShouldBe("-1");
        CalculatedText.FormatAnswer(1.23456, 3, ContentLanguage.En).ShouldBe("1.235");
    }
}
