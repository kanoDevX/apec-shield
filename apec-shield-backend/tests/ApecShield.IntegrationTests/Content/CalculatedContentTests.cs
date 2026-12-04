using System.Net;
using System.Text.Json;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;

namespace ApecShield.IntegrationTests.Content;

/// <summary>Teacher side of backend prompt 11: preview, validation with positions, time-limit rules, publish stability.</summary>
public sealed class CalculatedContentTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static object Definition(string formula = "0.0981 * rho * h", decimal minRho = 1.05m, decimal maxRho = 1.40m) => new
    {
        type = "calculated",
        variables = new object[]
        {
            new { name = "rho", min = minRho, max = maxRho, step = 0.01m, decimals = 2 },
            new { name = "h", min = 1000, max = 3000, step = 50, decimals = 0 },
        },
        formula,
        tolerance = new { type = "relative", value = 0.01m },
        answerDecimals = 2,
        unit = "bar",
    };

    private static object Question(object definition, int? timeLimitSeconds = null) => new
    {
        type = "Calculated",
        text = "<p>ρ = {rho}, h = {h}</p>",
        points = 2,
        answerKey = definition,
        timeLimitSeconds,
    };

    [Fact]
    public async Task Preview_ReturnsSamplesWithAnswersAndTheStudentText()
    {
        var teacher = await fixture.TeacherAsync();
        using var response = await teacher.PostAsync("/api/v1/questions/calculated/preview",
            new { definition = Definition(), samples = 5, text = "<p>ρ = {rho}<script>x</script></p>", language = "Ru" });

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        var body = await ApiClient.JsonAsync(response);
        body.GetProperty("stable").GetBoolean().ShouldBeTrue();
        body.GetProperty("unusedVariables").GetArrayLength().ShouldBe(0);
        var samples = body.GetProperty("samples").EnumerateArray().ToList();
        samples.Count.ShouldBe(5);
        foreach (var sample in samples)
        {
            var rho = sample.GetProperty("values").GetProperty("rho").GetDecimal();
            var h = sample.GetProperty("values").GetProperty("h").GetDecimal();
            rho.ShouldBeInRange(1.05m, 1.40m);
            (h % 50).ShouldBe(0m);
            sample.GetProperty("expected").GetDouble().ShouldBe(0.0981 * (double)rho * (double)h, 1e-9);
            sample.GetProperty("expectedText").GetString()!.ShouldContain(",");
            var text = sample.GetProperty("text").GetString()!;
            text.ShouldStartWith("<p>ρ = " + rho.ToString("F2", System.Globalization.CultureInfo.GetCultureInfo("ru-RU")));
            text.ShouldNotContain("script");
        }
    }

    [Theory]
    [InlineData("0.0981 * rho * depth", "UNKNOWN_VARIABLE", 15)]
    [InlineData("0.0981 * (rho * h", "FORMULA_UNBALANCED_PARENTHESES", 9)]
    [InlineData("System.IO.File.Delete(rho)", "FORMULA_INVALID_NUMBER", 6)]
    [InlineData("while(rho){}", "FORMULA_INVALID_CHARACTER", 10)]
    [InlineData("rho; DROP TABLE Users", "FORMULA_INVALID_CHARACTER", 3)]
    public async Task InvalidFormula_IsRejectedWithItsPosition(string formula, string code, int position)
    {
        var teacher = await fixture.TeacherAsync();
        using var preview = await teacher.PostAsync("/api/v1/questions/calculated/preview", new { definition = Definition(formula) });
        var error = await FieldErrorAsync(preview, "definition");
        error.GetProperty("code").GetString().ShouldBe(code);
        error.GetProperty("values").GetProperty("position").GetInt32().ShouldBe(position);

        var testId = await fixture.SeedDraftTestAsync();
        using var save = await teacher.PostAsync($"/api/v1/tests/{testId}/questions", Question(Definition(formula)));
        (await FieldErrorAsync(save, "answerKey")).GetProperty("code").GetString().ShouldBe(code);
    }

    [Fact]
    public async Task TenThousandNestedParentheses_AreRejected()
    {
        var teacher = await fixture.TeacherAsync();
        var formula = new string('(', 10_000) + "rho" + new string(')', 10_000);
        using var preview = await teacher.PostAsync("/api/v1/questions/calculated/preview", new { definition = Definition(formula) });
        (await FieldErrorAsync(preview, "definition")).GetProperty("code").GetString().ShouldBe("FORMULA_TOO_LONG");
    }

    [Fact]
    public async Task UnstableFormula_CannotBePublished()
    {
        var teacher = await fixture.TeacherAsync();
        var testId = await fixture.SeedDraftTestAsync();
        var unstable = Definition("sqrt(rho - 2) * h", minRho: 1.05m, maxRho: 1.40m);

        using (var preview = await teacher.PostAsync("/api/v1/questions/calculated/preview", new { definition = unstable }))
        {
            preview.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await ApiClient.JsonAsync(preview)).GetProperty("code").GetString().ShouldBe("FORMULA_UNSTABLE");
        }

        using (var save = await teacher.PostAsync($"/api/v1/tests/{testId}/questions", Question(unstable)))
        {
            save.StatusCode.ShouldBe(HttpStatusCode.Created, await save.Content.ReadAsStringAsync(Ct));
        }

        using var publish = await teacher.PostAsync($"/api/v1/tests/{testId}/publish");
        publish.StatusCode.ShouldBe(HttpStatusCode.BadRequest, await publish.Content.ReadAsStringAsync(Ct));
        (await publish.Content.ReadAsStringAsync(Ct)).ShouldContain("FORMULA_UNSTABLE");
    }

    [Fact]
    public async Task TimeLimit_NeedsLinearNavigation()
    {
        var teacher = await fixture.TeacherAsync();
        var testId = await fixture.SeedDraftTestAsync();

        using (var free = await teacher.PostAsync($"/api/v1/tests/{testId}/questions", Question(Definition(), timeLimitSeconds: 60)))
        {
            free.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await ApiClient.JsonAsync(free)).GetProperty("code").GetString().ShouldBe("TIME_LIMIT_REQUIRES_LINEAR");
        }

        using (var tooShort = await teacher.PostAsync($"/api/v1/tests/{testId}/questions", Question(Definition(), timeLimitSeconds: 5)))
        {
            (await FieldErrorAsync(tooShort, "timeLimitSeconds")).GetProperty("code").GetString().ShouldNotBeNullOrEmpty();
        }

        using (var settings = await teacher.GetAsync($"/api/v1/tests/{testId}"))
        {
            var test = await ApiClient.JsonAsync(settings);
            using var linear = await teacher.PutAsync($"/api/v1/tests/{testId}", Linear(test));
            linear.StatusCode.ShouldBe(HttpStatusCode.OK, await linear.Content.ReadAsStringAsync(Ct));
        }

        using (var timed = await teacher.PostAsync($"/api/v1/tests/{testId}/questions", Question(Definition(), timeLimitSeconds: 60)))
        {
            timed.StatusCode.ShouldBe(HttpStatusCode.Created, await timed.Content.ReadAsStringAsync(Ct));
            (await ApiClient.JsonAsync(timed)).GetProperty("timeLimitSeconds").GetInt32().ShouldBe(60);
        }

        using var back = await teacher.GetAsync($"/api/v1/tests/{testId}");
        var current = await ApiClient.JsonAsync(back);
        using var free2 = await teacher.PutAsync($"/api/v1/tests/{testId}", Linear(current, "Free"));
        free2.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ApiClient.JsonAsync(free2)).GetProperty("code").GetString().ShouldBe("TIME_LIMIT_REQUIRES_LINEAR");
    }

    /// <summary>The test's settings as a PUT body with another navigation mode.</summary>
    private static object Linear(JsonElement test, string mode = "Linear") => new
    {
        title = test.GetProperty("title").GetString(),
        availableFrom = test.GetProperty("availableFrom").GetDateTimeOffset(),
        availableUntil = test.GetProperty("availableUntil").GetDateTimeOffset(),
        durationMinutes = test.GetProperty("durationMinutes").GetInt32(),
        language = test.GetProperty("language").GetString(),
        navigationMode = mode,
        rowVersion = test.GetProperty("rowVersion").GetString(),
    };

    private static async Task<JsonElement> FieldErrorAsync(HttpResponseMessage response, string field)
    {
        var text = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, text);
        var errors = JsonDocument.Parse(text).RootElement.GetProperty("errors").EnumerateArray().ToList();
        return errors.FirstOrDefault(e => string.Equals(e.GetProperty("field").GetString(), field, StringComparison.Ordinal)) is { ValueKind: JsonValueKind.Object } error
            ? error
            : throw new ShouldAssertException($"No error for {field}: {text}");
    }
}
