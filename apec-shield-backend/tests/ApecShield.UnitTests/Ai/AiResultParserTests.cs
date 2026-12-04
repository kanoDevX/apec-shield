using System.Text.Json;
using ApecShield.Application.Features.Ai;
using ApecShield.Infrastructure.Ai;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Ai.Results;
using ApecShield.Infrastructure.Content;

namespace ApecShield.UnitTests.Ai;

public sealed class AiResultParserTests
{
    private static readonly string[] UnknownRefs = ["q_0000000000000000"];
    private static readonly string[] DraftWarnings = ["SCANNED_PDF_OCR_USED"];
    private readonly HmacPseudonymizer _pseudonymizer = AiTestData.Pseudonymizer();
    private readonly AiTextSanitizer _text = new(new HtmlRichTextSanitizer());

    [Fact]
    public void AttemptResult_MapsRefsBackToIds_AndReducesTheSummaryToPlainText()
    {
        var map = new PseudonymMap(_pseudonymizer);
        var question = Guid.NewGuid();
        var questionRef = map.Add(PseudonymKind.Question, question);

        var findings = AiResultParser.ParseAttempt(Json(new
        {
            riskScore = 72,
            riskLevel = "High",
            signals = new[]
            {
                new { code = "FAST_CORRECT_HARD", severity = "High", weight = 25, questionRefs = new[] { questionRef },
                    evidence = new { timeMs = 4200, cohortMedianMs = 38000 } },
            },
            summary = "<script>alert(1)</script><b>Very fast</b> answers\u0007 on hard questions.",
            summarySource = "llm",
            unexpected = "ignored",
        }), map, _text);

        findings.ShouldNotBeNull();
        findings.RiskScore.ShouldBe(72);
        findings.Summary.ShouldBe("Very fast answers on hard questions.");
        var stored = JsonSerializer.Deserialize<List<StoredSignal>>(findings.SignalsJson, AiJson.Options)!;
        stored.Single().QuestionIds.ShouldBe([question]);
        findings.SignalsJson.ShouldNotContain(questionRef);
    }

    [Theory]
    [MemberData(nameof(InvalidAttemptResults))]
    public void InvalidAttemptResults_AreRejected(string reason, object result)
    {
        var map = new PseudonymMap(_pseudonymizer);
        map.Add(PseudonymKind.Question, Guid.NewGuid());

        AiResultParser.ParseAttempt(Json(result), map, _text).ShouldBeNull(reason);
    }

    public static TheoryData<string, object> InvalidAttemptResults() => new()
    {
        { "score out of range", new { riskScore = 101, riskLevel = "High", signals = Array.Empty<object>(), summary = "s" } },
        { "unknown ref", new { riskScore = 10, riskLevel = "Low", summary = "s",
            signals = new[] { new { code = "X_Y", severity = "Low", weight = 1, questionRefs = UnknownRefs } } } },
        { "nested evidence", new { riskScore = 10, riskLevel = "Low", summary = "s",
            signals = new[] { new { code = "X_Y", severity = "Low", weight = 1, evidence = new { inner = new { a = 1 } } } } } },
        { "bad code", new { riskScore = 10, riskLevel = "Low", summary = "s",
            signals = new[] { new { code = "<b>", severity = "Low", weight = 1 } } } },
        { "numeric enum", new { riskScore = 10, riskLevel = 2, signals = Array.Empty<object>(), summary = "s" } },
        { "missing summary", new { riskScore = 10, riskLevel = "Low", signals = Array.Empty<object>() } },
        { "markup-only summary", new { riskScore = 10, riskLevel = "Low", signals = Array.Empty<object>(), summary = "<script>x</script>" } },
        { "missing signals", new { riskScore = 10, riskLevel = "Low", summary = "s" } },
    };

    [Fact]
    public void CohortResult_RequiresKnownDistinctAttempts()
    {
        var map = new PseudonymMap(_pseudonymizer);
        var a = map.Add(PseudonymKind.Attempt, Guid.NewGuid());
        var b = map.Add(PseudonymKind.Attempt, Guid.NewGuid());
        static object Pair(string first, string second, double rate = 0.5) => new
        {
            pairs = new[]
            {
                new { attemptRefA = first, attemptRefB = second, level = "Medium", sharedWrongAnswers = 4,
                    sharedWrongRate = rate, answerSyncScore = 0.2, essaySimilarity = (double?)null },
            },
            summary = "Two attempts share wrong answers.",
        };

        var findings = AiResultParser.ParseCohort(Json(Pair(a, b)), map, _text);
        findings.ShouldNotBeNull();
        findings.RiskScore.ShouldBe(AiResultParser.LevelScore(Domain.Integrity.RiskLevel.Medium));

        AiResultParser.ParseCohort(Json(Pair(a, a)), map, _text).ShouldBeNull();
        AiResultParser.ParseCohort(Json(Pair(a, "a_ffffffffffffffff")), map, _text).ShouldBeNull();
        AiResultParser.ParseCohort(Json(Pair(a, b, rate: 1.5)), map, _text).ShouldBeNull();
    }

    [Fact]
    public void ImportDraft_IsValidatedAndReserializedWithoutUnknownMembers()
    {
        var draft = AiResultParser.ParseImport(Json(new
        {
            detectedLanguage = "ru",
            questions = new[]
            {
                new { clientRef = "q1", type = "SingleChoice", text = "Что такое пористость?", points = 1, difficulty = "Medium",
                    options = new[] { new { text = "Доля пор", isCorrect = true }, new { text = "Масса", isCorrect = false } },
                    answerSource = "Marked", confidence = 0.93, warnings = Array.Empty<string>(), sourcePage = 2,
                    secretField = "dropped" },
            },
            warnings = DraftWarnings,
            stats = new { pages = 1, characters = 100, questionsFound = 1, chunks = 1 },
        }));

        draft.ShouldNotBeNull();
        draft.ShouldContain("Доля пор");
        draft.ShouldNotContain("secretField");
    }

    [Theory]
    [InlineData("""{"questions":[{"clientRef":"q1","type":"Poem","text":"t","points":1,"difficulty":"Easy","answerSource":"Marked","confidence":0.5}]}""")]
    [InlineData("""{"questions":[{"clientRef":"q1","type":"Essay","text":"t","points":1,"difficulty":"Easy","answerSource":"Guessed","confidence":0.5}]}""")]
    [InlineData("""{"questions":[{"clientRef":"q1","type":"Essay","text":"t","points":1,"difficulty":"Easy","answerSource":"Marked","confidence":1.5}]}""")]
    [InlineData("""{"questions":[{"clientRef":"q1","type":"Essay","text":" ","points":1,"difficulty":"Easy","answerSource":"Marked","confidence":0.5}]}""")]
    [InlineData("""{"questions":[{"clientRef":"../x","type":"Essay","text":"t","points":1,"difficulty":"Easy","answerSource":"Marked","confidence":0.5}]}""")]
    [InlineData("""{"detectedLanguage":"de","questions":[]}""")]
    [InlineData("""[]""")]
    public void InvalidDrafts_AreRejected(string json)
    {
        using var document = JsonDocument.Parse(json);
        AiResultParser.ParseImport(document.RootElement).ShouldBeNull();
    }

    [Theory]
    [InlineData("OPENROUTER_RATE_LIMITED", "OPENROUTER_RATE_LIMITED")]
    [InlineData("<script>", "AI_JOB_FAILED")]
    [InlineData(null, "AI_JOB_FAILED")]
    public void ErrorCodes_FromTheAiService_AreSanitized(string? code, string expected) =>
        AiResultParser.ErrorCode(code).ShouldBe(expected);

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value);
}
