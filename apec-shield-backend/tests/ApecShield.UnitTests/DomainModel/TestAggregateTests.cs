using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;

namespace ApecShield.UnitTests.DomainModel;

public sealed class TestAggregateTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 1, 8, 0, 0, TimeSpan.Zero);

    private static TestSettings Settings(int duration = 45, int? perAttempt = null) => new(
        Title: "Petroleum geology — midterm",
        Language: ContentLanguage.En,
        DurationMinutes: duration,
        AvailableFrom: Now,
        AvailableUntil: Now.AddDays(1),
        QuestionsPerAttempt: perAttempt);

    private static QuestionContent SingleChoice(params (string Text, bool Correct)[] options) => new(
        QuestionType.SingleChoice, "Which rock is a typical reservoir?", 1,
        Options: options.Select(o => new OptionDraft(o.Text, o.Correct)).ToList(), AnswerKey: new ChoiceKey());

    [Theory]
    [InlineData(0)]
    [InlineData(601)]
    public void Create_RejectsDurationOutOfRange(int minutes)
    {
        Should.Throw<DomainException>(() => Test.Create(Guid.NewGuid(), Settings(duration: minutes)))
            .Code.ShouldBe("TEST_DURATION_INVALID");
    }

    [Fact]
    public void Create_RejectsWindowThatEndsBeforeItStarts()
    {
        var settings = Settings() with { AvailableUntil = Now.AddMinutes(-1) };

        Should.Throw<DomainException>(() => Test.Create(Guid.NewGuid(), settings)).Code.ShouldBe("TEST_WINDOW_INVALID");
    }

    [Fact]
    public void Create_UsesSafeAntiCheatDefaults()
    {
        var test = Test.Create(Guid.NewGuid(), Settings());

        test.Status.ShouldBe(TestStatus.Draft);
        test.AntiCheat.ViolationMode.ShouldBe(ViolationMode.TerminateImmediately);
        test.AntiCheat.RequireFullscreen.ShouldBeTrue();
        test.AntiCheat.BlurToleranceMs.ShouldBe(1500);
        test.AntiCheat.HeartbeatTimeoutSeconds.ShouldBe(20);
    }

    [Fact]
    public void Publish_RequiresAtLeastOneQuestion()
    {
        var test = Test.Create(Guid.NewGuid(), Settings());

        Should.Throw<DomainException>(() => test.Publish(Now)).Code.ShouldBe("TEST_HAS_NO_QUESTIONS");
    }

    [Fact]
    public void Publish_RejectsInvalidQuestion()
    {
        var test = Test.Create(Guid.NewGuid(), Settings());
        test.AddQuestion(SingleChoice(("Sandstone", false), ("Granite", false)));

        Should.Throw<DomainException>(() => test.Publish(Now)).Code.ShouldBe("QUESTION_SINGLE_CHOICE_NEEDS_ONE_CORRECT");
        test.Status.ShouldBe(TestStatus.Draft);
    }

    [Fact]
    public void Publish_RejectsQuestionsPerAttemptLargerThanPool()
    {
        var test = Test.Create(Guid.NewGuid(), Settings(perAttempt: 2));
        test.AddQuestion(SingleChoice(("Sandstone", true), ("Granite", false)));

        Should.Throw<DomainException>(() => test.Publish(Now)).Code.ShouldBe("TEST_QUESTIONS_PER_ATTEMPT_TOO_LARGE");
    }

    [Fact]
    public void Published_TestLocksQuestions_AndUnpublishIsBlockedByAttempts()
    {
        var test = Test.Create(Guid.NewGuid(), Settings());
        test.AddQuestion(SingleChoice(("Sandstone", true), ("Granite", false)));
        test.Publish(Now);

        test.Status.ShouldBe(TestStatus.Published);
        Should.Throw<DomainException>(() => test.AddQuestion(SingleChoice(("A", true), ("B", false))))
            .Code.ShouldBe("TEST_QUESTIONS_LOCKED");
        Should.Throw<DomainException>(() => test.Unpublish(hasAttempts: true)).Code.ShouldBe("TEST_HAS_ATTEMPTS");

        test.Unpublish(hasAttempts: false);
        test.Status.ShouldBe(TestStatus.Draft);
        test.AddQuestion(SingleChoice(("A", true), ("B", false)));
        test.Questions.Count.ShouldBe(2);
    }

    [Fact]
    public void DeadlineFor_IsCappedByTheWindowEnd()
    {
        var test = Test.Create(Guid.NewGuid(), Settings(duration: 60));

        test.DeadlineFor(Now).ShouldBe(Now.AddMinutes(60));
        test.DeadlineFor(Now.AddDays(1).AddMinutes(-10)).ShouldBe(Now.AddDays(1));
    }

    [Fact]
    public void RemoveQuestion_RenumbersRemaining()
    {
        var test = Test.Create(Guid.NewGuid(), Settings());
        test.AddQuestion(SingleChoice(("A", true), ("B", false)));
        test.AddQuestion(SingleChoice(("C", true), ("D", false)));

        // Ids are assigned by the database; in memory both are empty, so remove by the first match.
        test.RemoveQuestion(Guid.Empty);

        test.Questions.Single().OrderIndex.ShouldBe(0);
    }

    [Fact]
    public void AntiCheat_RejectsOutOfRangeValues()
    {
        var settings = Settings() with { AntiCheat = new AntiCheatSettings { MaxWarnings = 5 } };

        Should.Throw<DomainException>(() => Test.Create(Guid.NewGuid(), settings))
            .Code.ShouldBe("ANTICHEAT_MAX_WARNINGS_INVALID");
    }
}
