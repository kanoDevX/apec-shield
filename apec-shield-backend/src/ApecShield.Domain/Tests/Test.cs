using ApecShield.Domain.Appeals;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;

namespace ApecShield.Domain.Tests;

/// <summary>
/// A test inside a module. Questions can change only while the test is a <see cref="TestStatus.Draft"/>;
/// a published test returns to draft only when no attempt exists, so drafts never have attempts.
/// <para>
/// Draw rules pick random bank questions per attempt. Publishing freezes each rule's pool into hidden
/// questions (<see cref="Question.DrawRuleId"/> set), so attempts, grading and review work on test questions
/// exactly like fixed ones and later bank edits change nothing. Unpublishing removes the pools again, so a
/// draft only ever holds fixed questions.
/// </para>
/// </summary>
public sealed class Test : Entity, IAuditable
{
    public const string TimeLimitRequiresLinear = "TIME_LIMIT_REQUIRES_LINEAR";
    public const string PracticeRestrictionCode = "PRACTICE_RESTRICTIONS_NOT_ALLOWED";

    private readonly List<Question> _questions = [];
    private readonly List<TestDrawRule> _drawRules = [];
    private readonly List<TestAllowedNetwork> _allowedNetworks = [];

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

    /// <summary>Exam, Quiz or Practice (F10).</summary>
    public TestKind Kind { get; private set; }

    /// <summary>Students can start only through an open classroom session (F07).</summary>
    public bool RequireSession { get; private set; }

    /// <summary>Networks the test may be taken from; empty = anywhere (F08).</summary>
    public IReadOnlyList<TestAllowedNetwork> AllowedNetworks => _allowedNetworks.AsReadOnly();

    public bool IsPractice => Kind == TestKind.Practice;

    public DateTimeOffset? PublishedAt { get; private set; }

    /// <summary>Days after the review opens in which students may appeal; 0 disables appeals (F13).</summary>
    public int AppealWindowDays { get; private set; } = AppealWindow.DefaultDays;

    public bool IsArchived { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public byte[] RowVersion { get; private set; } = [];

    /// <summary>Fixed questions and, once published, the hidden pool questions of draw rules.</summary>
    public IReadOnlyList<Question> Questions => _questions.AsReadOnly();

    /// <summary>The questions the teacher placed in the test (no pool questions).</summary>
    public IEnumerable<Question> FixedQuestions => _questions.Where(q => q.DrawRuleId is null);

    public IReadOnlyList<TestDrawRule> DrawRules => _drawRules.AsReadOnly();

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

    public void SetAppealWindow(int days)
    {
        AppealWindow.EnsureValidDays(days);
        AppealWindowDays = days;
    }

    public void SetAccessCodeHash(string? hash) =>
        AccessCodeHash = Guard.Optional(hash, "TEST_ACCESS_CODE_INVALID", DomainLimits.AccessCodeHash);

    public Question AddQuestion(QuestionContent content)
    {
        EnsureQuestionsEditable();
        EnsureTimeLimitAllowed(content);
        Guard.That(_questions.Count < DomainLimits.MaxQuestionsPerTest, "TEST_TOO_MANY_QUESTIONS");
        var question = Question.Create(content, _questions.Count);
        _questions.Add(question);
        return question;
    }

    /// <summary>Adds a copy of a bank version; the copy references the version it equals.</summary>
    public Question AddQuestionFromBank(QuestionContent content, BankVersionRef version)
    {
        ArgumentNullException.ThrowIfNull(version);
        EnsureQuestionsEditable();
        EnsureTimeLimitAllowed(content);
        Guard.That(_questions.Count < DomainLimits.MaxQuestionsPerTest, "TEST_TOO_MANY_QUESTIONS");
        Guard.That(!_questions.Exists(q => q.BankQuestionId == version.BankQuestionId), "TEST_BANK_QUESTION_DUPLICATE",
            "This bank question is already in the test.", DomainErrorKind.Conflict);
        var question = Question.CreateFromBank(content, _questions.Count, version);
        _questions.Add(question);
        return question;
    }

    /// <summary>"Update to vN": replaces a bank copy with another version of the same bank question (drafts only).</summary>
    public void ReplaceQuestionFromBank(Guid questionId, QuestionContent content, BankVersionRef version)
    {
        EnsureQuestionsEditable();
        EnsureTimeLimitAllowed(content);
        FindQuestion(questionId).ReplaceFromBank(content, version);
    }

    /// <summary>Marks a draft question as the copy of the bank version it was just saved as.</summary>
    public void LinkQuestionToBank(Guid questionId, BankVersionRef version)
    {
        EnsureQuestionsEditable();
        FindQuestion(questionId).LinkToBank(version);
    }

    public TestDrawRule AddDrawRule(DrawRuleSettings settings)
    {
        EnsureQuestionsEditable();
        Guard.That(_drawRules.Count < DomainLimits.MaxDrawRulesPerTest, "TEST_TOO_MANY_DRAW_RULES",
            $"A test has at most {DomainLimits.MaxDrawRulesPerTest} draw rules.");
        var rule = TestDrawRule.Create(settings, _drawRules.Count);
        _drawRules.Add(rule);
        return rule;
    }

    public void UpdateDrawRule(Guid ruleId, DrawRuleSettings settings)
    {
        EnsureQuestionsEditable();
        FindRule(ruleId).Update(settings);
    }

    public void RemoveDrawRule(Guid ruleId)
    {
        EnsureQuestionsEditable();
        _drawRules.Remove(FindRule(ruleId));
        for (var i = 0; i < _drawRules.Count; i++)
        {
            _drawRules[i].MoveTo(i);
        }
    }

    public void UpdateQuestion(Guid questionId, QuestionContent content)
    {
        EnsureQuestionsEditable();
        EnsureTimeLimitAllowed(content);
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

    /// <summary>
    /// Publishes the draft. <paramref name="pools"/> holds one resolved pool per draw rule (the application
    /// checks pool sizes against the database first); the pools are frozen into hidden questions here.
    /// </summary>
    public void Publish(DateTimeOffset now, IReadOnlyList<DrawPool>? pools = null)
    {
        Guard.That(Status == TestStatus.Draft, "TEST_NOT_DRAFT", "Only a draft can be published.", DomainErrorKind.Conflict);
        Guard.That(_questions.Count > 0 || _drawRules.Count > 0, "TEST_HAS_NO_QUESTIONS");
        Guard.That(QuestionsPerAttempt is null || QuestionsPerAttempt <= _questions.Count, "TEST_QUESTIONS_PER_ATTEMPT_TOO_LARGE");
        Guard.That(AvailableUntil > now, "TEST_WINDOW_IN_PAST");

        Guard.That(NavigationMode == NavigationMode.Linear || !_questions.Exists(q => q.TimeLimitSeconds is not null),
            TimeLimitRequiresLinear, "Questions with a time limit need linear navigation.");
        foreach (var question in _questions)
        {
            var problem = question.Validate();
            Guard.That(problem is null, problem ?? string.Empty, $"Question #{question.OrderIndex + 1} is invalid.");
        }

        FreezePools(pools ?? []);
        Status = TestStatus.Published;
        PublishedAt = now;
    }

    /// <summary>Returns a published test to draft. Allowed only while no attempt exists.</summary>
    public void Unpublish(bool hasAttempts)
    {
        Guard.That(Status == TestStatus.Published, "TEST_NOT_PUBLISHED", kind: DomainErrorKind.Conflict);
        Guard.That(!hasAttempts, "TEST_HAS_ATTEMPTS", "The test already has attempts; duplicate it instead.",
            DomainErrorKind.Conflict);
        _questions.RemoveAll(q => q.DrawRuleId is not null);
        _drawRules.ForEach(r => r.ClearResolution());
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
        ShuffleQuestions, ShuffleOptions, QuestionsPerAttempt, NavigationMode, ResultVisibility, PassingPercent, AntiCheat,
        Kind, RequireSession, _allowedNetworks.Select(n => n.NetworkId).ToList());

    /// <summary>Requires the session (or lifts the requirement) when a teacher opens a classroom session.</summary>
    public void SetRequireSession(bool required)
    {
        Guard.That(!required || !IsPractice, PracticeRestrictionCode, "Practice tests cannot require a classroom session.");
        RequireSession = required;
    }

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

    /// <summary>Fixed questions plus, per draw rule, count × points (known once the rule is resolved at publish).</summary>
    public decimal MaxScore =>
        _questions.Where(q => q.DrawRuleId is null).Sum(q => q.Points) + _drawRules.Sum(r => r.Count * (r.EffectivePoints ?? 0));

    private void Apply(TestSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        Guard.That(settings.DurationMinutes is >= 1 and <= DomainLimits.MaxDurationMinutes, "TEST_DURATION_INVALID");
        Guard.That(settings.AvailableUntil > settings.AvailableFrom, "TEST_WINDOW_INVALID");
        Guard.That(settings.MaxAttempts is >= 1 and <= 10, "TEST_MAX_ATTEMPTS_INVALID");
        Guard.That(settings.QuestionsPerAttempt is null or >= 1, "TEST_QUESTIONS_PER_ATTEMPT_INVALID");
        Guard.That(settings.PassingPercent is >= 0 and <= 100, "TEST_PASSING_PERCENT_INVALID");
        Guard.That(Enum.IsDefined(settings.Language), "TEST_LANGUAGE_INVALID");
        Guard.That(settings.NavigationMode == NavigationMode.Linear || !_questions.Exists(q => q.DrawRuleId is null && q.TimeLimitSeconds is not null),
            TimeLimitRequiresLinear, "Questions with a time limit need linear navigation.");
        Guard.That(Enum.IsDefined(settings.Kind), "TEST_KIND_INVALID");
        var networks = (settings.AllowedNetworkIds ?? []).Distinct().ToList();
        Guard.That(networks.Count <= DomainLimits.MaxNetworksPerTest && !networks.Contains(Guid.Empty), "TEST_NETWORKS_INVALID");
        Guard.That(settings.Kind != TestKind.Practice || (!settings.RequireSession && networks.Count == 0), PracticeRestrictionCode,
            "Practice tests cannot require a classroom session or a network.");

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
        Kind = settings.Kind;
        RequireSession = settings.RequireSession;
        _allowedNetworks.RemoveAll(n => !networks.Contains(n.NetworkId));
        foreach (var networkId in networks.Where(id => !_allowedNetworks.Exists(n => n.NetworkId == id)))
        {
            _allowedNetworks.Add(new TestAllowedNetwork(Id, networkId));
        }
    }

    /// <summary>A per-question time limit only works when students cannot come back to the question (F06).</summary>
    private void EnsureTimeLimitAllowed(QuestionContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Guard.That(content.TimeLimitSeconds is null || NavigationMode == NavigationMode.Linear, TimeLimitRequiresLinear,
            "A question time limit needs linear navigation.");
    }

    private void EnsureQuestionsEditable() =>
        Guard.That(Status == TestStatus.Draft, "TEST_QUESTIONS_LOCKED",
            "Questions can be changed only while the test is a draft without attempts.", DomainErrorKind.Conflict);

    private void FreezePools(IReadOnlyList<DrawPool> pools)
    {
        Guard.That(pools.Count == _drawRules.Count && _drawRules.TrueForAll(r => pools.Count(p => p.RuleId == r.Id) == 1),
            "DRAW_POOLS_INCOMPLETE");
        var order = _questions.Count;
        foreach (var rule in _drawRules)
        {
            var items = pools.Single(p => p.RuleId == rule.Id).Items;
            Guard.That(items.Count >= rule.Count, "DRAW_POOL_TOO_SMALL");
            Guard.That(items.Select(i => i.Version.BankQuestionId).Distinct().Count() == items.Count, "DRAW_POOL_DUPLICATE");
            var points = rule.PointsEach ?? items[0].Content.Points;
            Guard.That(rule.PointsEach is not null || items.All(i => i.Content.Points == points), "DRAW_POINTS_DIFFER",
                "Questions of the pool have different points; set the points per drawn question.");
            rule.Resolve(points);
            foreach (var item in items)
            {
                var content = item.Content with { Points = points };
                _questions.Add(Question.CreateFromBank(content, order++, item.Version, rule.Id));
            }
        }
    }

    private TestDrawRule FindRule(Guid ruleId) =>
        _drawRules.Find(r => r.Id == ruleId)
        ?? throw new DomainException("DRAW_RULE_NOT_FOUND", "Draw rule not found in this test.", DomainErrorKind.Validation);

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
