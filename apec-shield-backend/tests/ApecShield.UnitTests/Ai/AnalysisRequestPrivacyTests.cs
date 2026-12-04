using System.Text.Json;
using System.Text.RegularExpressions;
using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Ai;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Ai.Requests;

namespace ApecShield.UnitTests.Ai;

/// <summary>
/// Spec §12.5/§12.7 and BE07 §3: a serialized analysis request contains only refs, enum names and numbers —
/// no ids from the database (except the shared job id), no names, IP hashes, user agents, question or answer text,
/// and no violation details. Essays appear only in cohort requests.
/// </summary>
public sealed partial class AnalysisRequestPrivacyTests
{
    private static readonly DateTimeOffset Start = new(2026, 11, 2, 9, 0, 0, TimeSpan.Zero);
    private readonly Guid _jobId = Guid.NewGuid();
    private readonly HmacPseudonymizer _pseudonymizer = AiTestData.Pseudonymizer();

    [Fact]
    public void AttemptAnalysisRequest_ContainsNoPersonalDataOrIds()
    {
        var scenario = Scenario.Create();
        var map = new PseudonymMap(_pseudonymizer);
        var visit = QuestionVisit.Enter(scenario.Attempt.Id, scenario.Choice.Id, Start.AddSeconds(5));
        visit.Leave(Start.AddSeconds(25));
        var violation = ViolationEvent.Record(scenario.Attempt.Id, ViolationType.TabHidden, Start.AddMinutes(2),
            ViolationAction.Logged, Start.AddMinutes(2), 900, "{\"title\":\"DETAILS-SECRET\"}");

        var request = AttemptAnalysisRequestFactory.Create(_jobId, "ru",
            new AttemptAnalysisSource(scenario.Attempt, scenario.Test, [scenario.Choice, scenario.Essay], [visit], [violation],
                scenario.Other.Questions, CohortAttempts: 2), map);
        var json = JsonSerializer.Serialize(request, AiJson.Options);

        AssertNoLeak(json, scenario, allowEssay: false);
        request.Questions.Count.ShouldBe(2);
        request.Questions[0].FirstViewedOffsetMs.ShouldBe(5000);
        request.Questions[0].AnsweredOffsetMs.ShouldBe(20_000);
        request.Visits.Single().LeftOffsetMs.ShouldBe(25_000);
        request.Violations.Single().OffsetMs.ShouldBe(120_000);
        request.UsedSeconds.ShouldBe(600);
        map.TryResolve(request.AttemptRef, PseudonymKind.Attempt, out var attemptId).ShouldBeTrue();
        attemptId.ShouldBe(scenario.Attempt.Id);
    }

    [Fact]
    public void CohortRequest_ContainsTokensAndEssaysButNoIdsOrPersonalData()
    {
        var scenario = Scenario.Create();
        var map = new PseudonymMap(_pseudonymizer);

        var request = CohortAnalysisRequestFactory.Create(_jobId, "en",
            new CohortAnalysisSource(scenario.Test, [scenario.Attempt, scenario.Other]), map, _pseudonymizer);
        var json = JsonSerializer.Serialize(request, AiJson.Options);

        AssertNoLeak(json, scenario, allowEssay: true);
        request.Essays.ShouldContain(e => string.Equals(e.Text, Scenario.EssayText, StringComparison.Ordinal));
        var choiceRef = map.Add(PseudonymKind.Question, scenario.Choice.Id);
        var tokens = request.Attempts.SelectMany(a => a.Answers)
            .Where(a => string.Equals(a.QuestionRef, choiceRef, StringComparison.Ordinal))
            .Select(a => a.AnswerToken).ToList();
        tokens.Count.ShouldBe(2);
        tokens.Distinct(StringComparer.Ordinal).Count().ShouldBe(1, "the same option chosen twice must give the same token");
        request.Attempts.Min(a => a.StartedAtEpochMs).ShouldBe(0);
    }

    private void AssertNoLeak(string json, Scenario scenario, bool allowEssay)
    {
        var guids = GuidPattern().Matches(json).Select(m => m.Value).ToList();
        guids.ShouldAllBe(g => g == _jobId.ToString("D"), "only the shared job id may appear as a GUID");
        foreach (var id in scenario.AllIds())
        {
            json.ShouldNotContain(id.ToString("N"), Case.Insensitive);
        }

        foreach (var secret in new[] { "QUESTION-TEXT", "OPTION-TEXT", "TEST-TITLE", "IPHASH", "AGENT-STRING", "DETAILS-SECRET" })
        {
            json.ShouldNotContain(secret, Case.Insensitive);
        }

        if (!allowEssay)
        {
            json.ShouldNotContain(Scenario.EssayText, Case.Insensitive);
        }
    }

    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.None, 1000)]
    private static partial Regex GuidPattern();

    private sealed record Scenario(Test Test, Question Choice, Question Essay, Attempt Attempt, Attempt Other, Guid StudentId)
    {
        public const string EssayText = "STUDENT-ESSAY-TEXT about reservoirs";

        public static Scenario Create()
        {
            var test = AiTestData.WithId(Test.Create(Guid.NewGuid(),
                new TestSettings("TEST-TITLE", ContentLanguage.En, 30, Start.AddHours(-1), Start.AddDays(1))));
            var choice = AiTestData.WithId(test.AddQuestion(new QuestionContent(QuestionType.SingleChoice,
                "<p>QUESTION-TEXT: what is <b>porosity</b>?</p>", 2,
                Options: [new OptionDraft("OPTION-TEXT right", true), new OptionDraft("OPTION-TEXT wrong", false)])));
            foreach (var option in choice.Options)
            {
                AiTestData.WithId(option);
            }

            var essay = AiTestData.WithId(test.AddQuestion(new QuestionContent(QuestionType.Essay, "QUESTION-TEXT essay", 5,
                AnswerKey: new EssayKey(300))));
            var student = Guid.NewGuid();
            var attempt = Answered(test, choice, essay, student);
            var other = Answered(test, choice, essay, Guid.NewGuid());
            return new Scenario(test, choice, essay, attempt, other, student);
        }

        public IEnumerable<Guid> AllIds() =>
            new[] { Test.Id, Test.ModuleId, Choice.Id, Essay.Id, Attempt.Id, Other.Id, StudentId, Other.StudentId }
                .Concat(Choice.Options.Select(o => o.Id));

        private static Attempt Answered(Test test, Question choice, Question essay, Guid student)
        {
            var attempt = AiTestData.WithId(Attempt.Start(new AttemptStart(test.Id, student, 1, Start, Start.AddMinutes(30),
                new string('a', 64), [new AttemptQuestionSeed(choice.Id, null), new AttemptQuestionSeed(essay.Id, null)],
                IpHash: "IPHASH-0123", UserAgent: "AGENT-STRING Mozilla/5.0")));
            var first = attempt.Questions[0];
            first.MarkViewed(Start.AddSeconds(5));
            first.SetAnswer(QuestionType.SingleChoice, new SingleChoiceAnswer(choice.Options.First(o => o.IsCorrect).Id),
                Start.AddSeconds(20));
            first.AddTime(15_000);
            first.ApplyAutoGrade(true, 2);
            attempt.Questions[1].SetAnswer(QuestionType.Essay, new EssayAnswer(EssayText), Start.AddMinutes(5));
            attempt.Submit(Start.AddMinutes(10));
            return attempt;
        }
    }
}
