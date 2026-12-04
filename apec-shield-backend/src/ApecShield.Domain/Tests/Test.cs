using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;

namespace ApecShield.Domain.Tests;

/// <summary>
/// A test inside a module. Questions can change only while the test is a <see cref="TestStatus.Draft"/>;
/// a published test returns to draft only when no attempt exists, so drafts never have attempts.
/// </summary>
public sealed class Test : Entity, IAuditable
{
    private readonly List<Question> _questions = [];

    private Test()
    {
        Title = string.Empty;
        AntiCheat = AntiCheatSettings.Default;
    }

    public Guid ModuleId { get; private set; }

    public string Title { get; private set; }

    public string? Description { get; private set; }

    public string? Instructions { get; private set; }

    public ContentLanguage Language { get; private set; }

    public TestStatus Status { get; private set; }

    public int DurationMinutes { get; private set; }

    public DateTimeOffset AvailableFrom { get; private set; }

    public DateTimeOffset AvailableUntil { get; private set; }

    public int MaxAttempts { get; private set; }

    public bool ShuffleQuestions { get; private set; }

    public bool ShuffleOptions { get; private set; }

    /// <summary>Size of the random subset served per attempt; <c>null</c> = all questions.</summary>
    public int? QuestionsPerAttempt { get; private set; }

    public NavigationMode NavigationMode { get; private set; }

    public ResultVisibility ResultVisibility { get; private set; }

    public decimal PassingPercent { get; private set; }

    /// <summary>Hash of the optional access code (hashing is done by the application layer).</summary>
    public string? AccessCodeHash { get; private set; }

    public AntiCheatSettings AntiCheat { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public bool IsArchived { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyList<Question> Questions => _questions.AsReadOnly();

    public static Test Create(Guid moduleId, TestSettings settings)
    {
        var test = new Test
        {
            ModuleId = Guard.NotEmpty(moduleId, "TEST_MODULE_REQUIRED"),
            Status = TestStatus.Draft,
        };
        test.Apply(settings);
        return test;
    }

    public void UpdateSettings(TestSettings settings)
    {
        Guard.That(Status is TestStatus.Draft or TestStatus.Published, "TEST_NOT_EDITABLE",
            "Closed or archived tests cannot be edited.", DomainErrorKind.Conflict);
        Apply(settings);
    }

    public void SetAccessCodeHash(string? hash) =>
        AccessCodeHash = Guard.Optional(hash, "TEST_ACCESS_CODE_INVALID", DomainLimits.AccessCodeHash);

    public Question AddQuestion(QuestionContent content)
    {
        EnsureQuestionsEditable();
        Guard.That(_questions.Count < DomainLimits.MaxQuestionsPerTest, "TEST_TOO_MANY_QUESTIONS");
        var question = Question.Create(content, _questions.Count);
        _questions.Add(question);
        return question;
    }

    public void UpdateQuestion(Guid questionId, QuestionContent content)
    {
        EnsureQuestionsEditable();
        FindQuestion(questionId).Update(content);
    }

    public void RemoveQuestion(Guid questionId)
    {
        EnsureQuestionsEditable();
        _questions.Remove(FindQuestion(questionId));
        Renumber();
    }

    /// <summary>Reorders questions; <paramref name="orderedIds"/> must contain every question exactly once.</summary>
    public void ReorderQuestions(IReadOnlyList<Guid> orderedIds)
    {
        ArgumentNullException.ThrowIfNull(orderedIds);
        EnsureQuestionsEditable();
        Guard.That(orderedIds.Count == _questions.Count && orderedIds.Distinct().Count() == orderedIds.Count
            && orderedIds.All(id => _questions.Exists(q => q.Id == id)), "TEST_REORDER_INVALID");

        for (var i = 0; i < orderedIds.Count; i++)
        {
            FindQuestion(orderedIds[i]).MoveTo(i);
        }

        _questions.Sort((a, b) => a.OrderIndex.CompareTo(b.OrderIndex));
    }

    public void Publish(DateTimeOffset now)
    {
        Guard.That(Status == TestStatus.Draft, "TEST_NOT_DRAFT", "Only a draft can be published.", DomainErrorKind.Conflict);
        Guard.That(_questions.Count > 0, "TEST_HAS_NO_QUESTIONS");
        Guard.That(QuestionsPerAttempt is null || QuestionsPerAttempt <= _questions.Count, "TEST_QUESTIONS_PER_ATTEMPT_TOO_LARGE");
        Guard.That(AvailableUntil > now, "TEST_WINDOW_IN_PAST");

        foreach (var question in _questions)
        {
            var problem = question.Validate();
            Guard.That(problem is null, problem ?? string.Empty, $"Question #{question.OrderIndex + 1} is invalid.");
        }

        Status = TestStatus.Published;
        PublishedAt = now;
    }

    /// <summary>Returns a published test to draft. Allowed only while no attempt exists.</summary>
    public void Unpublish(bool hasAttempts)
    {
        Guard.That(Status == TestStatus.Published, "TEST_NOT_PUBLISHED", kind: DomainErrorKind.Conflict);
        Guard.That(!hasAttempts, "TEST_HAS_ATTEMPTS", "The test already has attempts; duplicate it instead.",
            DomainErrorKind.Conflict);
        Status = TestStatus.Draft;
        PublishedAt = null;
    }

    public void Close()
    {
        Guard.That(Status == TestStatus.Published, "TEST_NOT_PUBLISHED", kind: DomainErrorKind.Conflict);
        Status = TestStatus.Closed;
    }

    /// <summary>Allows new attempts again after <see cref="Close"/> (the time window still applies).</summary>
    public void Reopen()
    {
        Guard.That(Status == TestStatus.Closed, "TEST_NOT_CLOSED", kind: DomainErrorKind.Conflict);
        Status = TestStatus.Published;
    }

    /// <summary>The current settings, e.g. as the starting point of a copy.</summary>
    public TestSettings CurrentSettings() => new(
        Title, Language, DurationMinutes, AvailableFrom, AvailableUntil, Description, Instructions, MaxAttempts,
        ShuffleQuestions, ShuffleOptions, QuestionsPerAttempt, NavigationMode, ResultVisibility, PassingPercent, AntiCheat);

    public void Archive()
    {
        Status = TestStatus.Archived;
        IsArchived = true;
    }

    /// <summary>Whether a student may start an attempt at <paramref name="now"/> (status and time window only).</summary>
    public bool IsOpenAt(DateTimeOffset now) =>
        Status == TestStatus.Published && !IsArchived && now >= AvailableFrom && now < AvailableUntil;

    /// <summary>
    /// Whether a student may start an attempt, taking a personal window extension
    /// (<see cref="TestStudentOverride.AvailableUntil"/>) into account. Closed tests stay closed.
    /// </summary>
    public bool IsOpenAt(DateTimeOffset now, DateTimeOffset? personalUntil) =>
        Status == TestStatus.Published && !IsArchived && now >= AvailableFrom && now < WindowEnd(personalUntil);

    /// <summary>The later of the test window and a personal extension.</summary>
    public DateTimeOffset WindowEnd(DateTimeOffset? personalUntil) =>
        personalUntil is { } personal && personal > AvailableUntil ? personal : AvailableUntil;

    /// <summary>Deadline for an attempt started at <paramref name="now"/>: min(now + duration, window end).</summary>
    public DateTimeOffset DeadlineFor(DateTimeOffset now) => DeadlineFor(now, 0, null);

    /// <summary>Deadline with extra minutes and a personal window: min(now + duration + extra, window end).</summary>
    public DateTimeOffset DeadlineFor(DateTimeOffset now, int extraMinutes, DateTimeOffset? personalUntil)
    {
        var byDuration = now.AddMinutes(DurationMinutes + extraMinutes);
        var windowEnd = WindowEnd(personalUntil);
        return byDuration < windowEnd ? byDuration : windowEnd;
    }

    public decimal MaxScore => _questions.Sum(q => q.Points);

    private void Apply(TestSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Guard.That(settings.DurationMinutes is >= 1 and <= DomainLimits.MaxDurationMinutes, "TEST_DURATION_INVALID");
        Guard.That(settings.AvailableUntil > settings.AvailableFrom, "TEST_WINDOW_INVALID");
        Guard.That(settings.MaxAttempts is >= 1 and <= 10, "TEST_MAX_ATTEMPTS_INVALID");
        Guard.That(settings.QuestionsPerAttempt is null or >= 1, "TEST_QUESTIONS_PER_ATTEMPT_INVALID");
        Guard.That(settings.PassingPercent is >= 0 and <= 100, "TEST_PASSING_PERCENT_INVALID");
        Guard.That(Enum.IsDefined(settings.Language), "TEST_LANGUAGE_INVALID");

        Title = Guard.NotBlank(settings.Title, "TEST_TITLE_INVALID", DomainLimits.TestTitle);
        Description = Guard.Optional(settings.Description, "TEST_DESCRIPTION_INVALID", DomainLimits.Description);
        Instructions = Guard.Optional(settings.Instructions, "TEST_INSTRUCTIONS_INVALID", DomainLimits.Instructions);
        Language = settings.Language;
        DurationMinutes = settings.DurationMinutes;
        AvailableFrom = settings.AvailableFrom;
        AvailableUntil = settings.AvailableUntil;
        MaxAttempts = settings.MaxAttempts;
        ShuffleQuestions = settings.ShuffleQuestions;
        ShuffleOptions = settings.ShuffleOptions;
        QuestionsPerAttempt = settings.QuestionsPerAttempt;
        NavigationMode = settings.NavigationMode;
        ResultVisibility = settings.ResultVisibility;
        PassingPercent = settings.PassingPercent;
        AntiCheat = (settings.AntiCheat ?? AntiCheatSettings.Default).Validated();
    }

    private void EnsureQuestionsEditable() =>
        Guard.That(Status == TestStatus.Draft, "TEST_QUESTIONS_LOCKED",
            "Questions can be changed only while the test is a draft without attempts.", DomainErrorKind.Conflict);

    private Question FindQuestion(Guid questionId) =>
        _questions.Find(q => q.Id == questionId)
        ?? throw new DomainException("QUESTION_NOT_FOUND", "Question not found in this test.", DomainErrorKind.Validation);

    private void Renumber()
    {
        for (var i = 0; i < _questions.Count; i++)
        {
            _questions[i].MoveTo(i);
        }
    }
}
