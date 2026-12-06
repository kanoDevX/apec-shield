using ApecShield.Application.Common;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Tests;
using ApecShield.Domain.Appeals;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Bank;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Content;

internal sealed class TestService(
    ApecShieldDbContext db,
    OwnedContent owned,
    IAccessCodeHasher accessCodes,
    TimeProvider time,
    IAuditLogger audit,
    DrawPoolResolver drawPools,
    NetworkGuard networks,
    INotificationPublisher notifications) : ITestService
{
    public const string NotFoundCode = "TEST_NOT_FOUND";
    public const string LockedCode = "TEST_LOCKED_HAS_ATTEMPTS";
    public const string NotPublishableCode = "TEST_NOT_PUBLISHABLE";
    public const string NetworksInvalidCode = "TEST_NETWORKS_INVALID";

    private const string CopySuffix = " (copy)";
    private static readonly Error NotFound = Error.NotFound(NotFoundCode);

    public async Task<Result<IReadOnlyList<TestDto>>> ListAsync(Guid moduleId, bool includeArchived, CancellationToken cancellationToken)
    {
        if (!await owned.IsModuleAsync(moduleId, cancellationToken))
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        var tests = owned.Tests(includeArchived).Where(t => t.ModuleId == moduleId)
            .OrderByDescending(t => t.CreatedAt);
        var rows = await Project(tests).ToListAsync(cancellationToken);
        return rows.ConvertAll(r => r.ToDto());
    }

    public async Task<Result<TestDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var row = await Project(owned.Tests().Where(t => t.Id == id)).SingleOrDefaultAsync(cancellationToken);
        return row is null ? NotFound : row.ToDto();
    }

    public async Task<Result<TestDto>> CreateAsync(Guid moduleId, SaveTestRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await owned.IsActiveModuleAsync(moduleId, cancellationToken))
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        if (await UnknownNetworksAsync(request, cancellationToken) is { } networkError)
        {
            return networkError;
        }

        var test = Test.Create(moduleId, ToSettings(request));
        test.SetAppealWindow(request.AppealWindowDays ?? AppealWindow.DefaultDays);
        if (!string.IsNullOrWhiteSpace(request.AccessCode))
        {
            test.SetAccessCodeHash(accessCodes.Hash(request.AccessCode));
        }

        db.Tests.Add(test);
        audit.Add(AuditActions.TestCreated, "Test", test.Id.ToString(), new { moduleId });
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(test.Id, cancellationToken);
    }

    public async Task<Result<TestDto>> UpdateAsync(Guid id, SaveTestRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        // Questions are loaded so the domain can refuse free navigation while a question has a time limit (F06).
        var test = await owned.Tests(includeArchived: false).Include(t => t.Questions).Include(t => t.AllowedNetworks)
            .SingleOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (test is null)
        {
            return NotFound;
        }

        if (RowVersions.Expect(db.Entry(test), request.RowVersion) is { } versionError)
        {
            return versionError;
        }

        if (await UnknownNetworksAsync(request, cancellationToken) is { } networkError)
        {
            return networkError;
        }

        var settings = ToSettings(request);
        if (await owned.HasAttemptsAsync(id, cancellationToken) && LockedSettingChanged(test, settings) is { } field)
        {
            return Error.Validation(LockedCode, [new FieldError(field, LockedCode)],
                "Students have already taken this test; only the time window, a longer duration, attempts, "
                + "result visibility and texts can change.");
        }

        test.UpdateSettings(settings);
        if (request.AppealWindowDays is { } appealDays)
        {
            test.SetAppealWindow(appealDays);
        }

        if (request.RemoveAccessCode)
        {
            test.SetAccessCodeHash(null);
        }
        else if (!string.IsNullOrWhiteSpace(request.AccessCode))
        {
            test.SetAccessCodeHash(accessCodes.Hash(request.AccessCode));
        }

        audit.Add(AuditActions.TestSettingsChanged, "Test", id.ToString(),
            new { test.Kind, test.RequireSession, networks = test.AllowedNetworks.Count });
        await db.SaveChangesAsync(cancellationToken);
        networks.Forget(id);
        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result<TestDto>> PublishAsync(Guid id, CancellationToken cancellationToken)
    {
        var test = await owned.TestWithQuestionsAsync(id, cancellationToken);
        if (test is null || test.IsArchived)
        {
            return NotFound;
        }

        if (test.Status != TestStatus.Draft)
        {
            return Error.Conflict("TEST_NOT_DRAFT");
        }

        // Draw rule pools are resolved now and frozen into the test, so later bank edits change nothing.
        var candidates = await drawPools.CandidatesAsync(test, cancellationToken);
        var problems = PublishProblems(test, time.GetUtcNow());
        problems.AddRange(DrawPoolResolver.Problems(candidates));
        var pools = problems.Count == 0 ? await drawPools.LoadAsync(candidates, cancellationToken) : [];
        problems.AddRange(DrawPoolResolver.PointProblems(problems.Count == 0 ? candidates : [], pools));
        problems.AddRange(DrawPoolResolver.AltTextProblems(pools.Count > 0 ? candidates : [], pools));
        if (problems.Count > 0)
        {
            var tooSmall = problems.Find(p => string.Equals(p.Code, DrawPoolResolver.PoolTooSmallCode, StringComparison.Ordinal));
            return Error.Validation(tooSmall is null ? NotPublishableCode : DrawPoolResolver.PoolTooSmallCode, problems,
                tooSmall?.Values is { } numbers
                    ? $"A draw rule needs {numbers["required"]} questions but its pool has {numbers["available"]}."
                    : $"{problems.Count} problem(s) must be fixed before publishing.");
        }

        test.Publish(time.GetUtcNow(), pools);
        notifications.Publish(new NotificationMessage(NotificationTypes.TestOpened, [],
            NotificationPayload.Of(("moduleId", test.ModuleId), ("testId", test.Id)), NotificationAudience.StudentsOfModule));
        return await TransitionSavedAsync(test, AuditActions.TestPublished, cancellationToken);
    }

    public async Task<Result<TestDto>> UnpublishAsync(Guid id, CancellationToken cancellationToken)
    {
        var test = await owned.Tests(includeArchived: false).SingleOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (test is null)
        {
            return NotFound;
        }

        test.Unpublish(await owned.HasAttemptsAsync(id, cancellationToken));
        return await TransitionSavedAsync(test, AuditActions.TestUnpublished, cancellationToken);
    }

    public Task<Result<TestDto>> CloseAsync(Guid id, CancellationToken cancellationToken) =>
        TransitionAsync(id, t => t.Close(), AuditActions.TestClosed, cancellationToken);

    public Task<Result<TestDto>> ReopenAsync(Guid id, CancellationToken cancellationToken) =>
        TransitionAsync(id, t => t.Reopen(), AuditActions.TestReopened, cancellationToken);

    public Task<Result<TestDto>> ArchiveAsync(Guid id, CancellationToken cancellationToken) =>
        TransitionAsync(id, t => t.Archive(), AuditActions.TestArchived, cancellationToken);

    public async Task<Result<TestDto>> DuplicateAsync(Guid id, DuplicateTestRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var source = await owned.TestWithQuestionsAsync(id, cancellationToken);
        if (source is null)
        {
            return NotFound;
        }

        var targetModuleId = request.TargetModuleId ?? source.ModuleId;
        if (!await owned.IsActiveModuleAsync(targetModuleId, cancellationToken))
        {
            return Error.Validation(ModuleService.NotFoundCode, [new FieldError("targetModuleId", ModuleService.NotFoundCode)]);
        }

        var settings = source.CurrentSettings();
        var title = settings.Title.Length + CopySuffix.Length <= Domain.Common.DomainLimits.TestTitle
            ? settings.Title + CopySuffix
            : settings.Title;
        var copy = Test.Create(targetModuleId, settings with { Title = title });
        copy.SetAccessCodeHash(source.AccessCodeHash);
        copy.SetAppealWindow(source.AppealWindowDays);

        // Images are immutable stored files, so the copy references them. Exact bank copies stay linked to their
        // version; draw rules are copied (their pools are resolved again when the copy is published).
        foreach (var question in source.FixedQuestions.OrderBy(q => q.OrderIndex))
        {
            var content = BankMapper.ContentOf(question);
            if (question is { BankQuestionId: { } bankId, BankQuestionVersionId: { } versionId, BankVersionNo: { } versionNo })
            {
                copy.AddQuestionFromBank(content, new BankVersionRef(bankId, versionId, versionNo));
            }
            else
            {
                copy.AddQuestion(content);
            }
        }

        foreach (var rule in source.DrawRules.OrderBy(r => r.OrderIndex))
        {
            copy.AddDrawRule(rule.ToSettings());
        }

        db.Tests.Add(copy);
        audit.Add(AuditActions.TestDuplicated, "Test", copy.Id.ToString(), new { from = id });
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(copy.Id, cancellationToken);
    }

    public async Task<Result<TestPreviewDto>> PreviewAsync(Guid id, CancellationToken cancellationToken)
    {
        var test = await owned.TestWithQuestionsAsync(id, cancellationToken);
        if (test is null)
        {
            return NotFound;
        }

        var dto = await GetAsync(id, cancellationToken);
        return new TestPreviewDto(dto.Value, test.FixedQuestions.OrderBy(q => q.OrderIndex).Select(QuestionMapper.ToDto).ToList());
    }

    /// <summary>Every reason the test cannot be published, with a field path per problem.</summary>
    internal static List<FieldError> PublishProblems(Test test, DateTimeOffset now)
    {
        var problems = new List<FieldError>();
        var fixedCount = test.FixedQuestions.Count();
        if (fixedCount == 0 && test.DrawRules.Count == 0)
        {
            problems.Add(new FieldError("questions", "TEST_HAS_NO_QUESTIONS"));
        }

        if (test.QuestionsPerAttempt is { } perAttempt && perAttempt > fixedCount)
        {
            problems.Add(new FieldError("questionsPerAttempt", "TEST_QUESTIONS_PER_ATTEMPT_TOO_LARGE"));
        }

        if (test.AvailableUntil <= now)
        {
            problems.Add(new FieldError("availableUntil", "TEST_WINDOW_IN_PAST"));
        }

        problems.AddRange(test.FixedQuestions.OrderBy(q => q.OrderIndex)
            .Select(q => (q, problem: q.Validate()))
            .Where(x => x.problem is not null)
            .Select(x => new FieldError($"questions[{x.q.OrderIndex}]", x.problem!)));
        return problems;
    }

    /// <summary>Returns the first setting that may not change once attempts exist, or <c>null</c>.</summary>
    private static string? LockedSettingChanged(Test test, TestSettings next)
    {
        if (next.Kind != test.Kind)
        {
            return "kind";
        }

        if (next.Language != test.Language)
        {
            return "language";
        }

        if (next.DurationMinutes < test.DurationMinutes)
        {
            return "durationMinutes"; // extending is allowed, shortening is not
        }

        if (next.ShuffleQuestions != test.ShuffleQuestions || next.ShuffleOptions != test.ShuffleOptions)
        {
            return next.ShuffleQuestions != test.ShuffleQuestions ? "shuffleQuestions" : "shuffleOptions";
        }

        if (next.QuestionsPerAttempt != test.QuestionsPerAttempt)
        {
            return "questionsPerAttempt";
        }

        if (next.NavigationMode != test.NavigationMode)
        {
            return "navigationMode";
        }

        if (next.PassingPercent != test.PassingPercent)
        {
            return "passingPercent";
        }

        return (next.AntiCheat ?? AntiCheatSettings.Default).Validated() != test.AntiCheat ? "antiCheat" : null;
    }

    private static TestSettings ToSettings(SaveTestRequest request) => new(
        request.Title.Trim(),
        LanguageCodes.ToContentLanguage(request.Language),
        request.DurationMinutes,
        request.AvailableFrom,
        request.AvailableUntil,
        request.Description?.Trim(),
        request.Instructions?.Trim(),
        request.MaxAttempts,
        request.ShuffleQuestions,
        request.ShuffleOptions,
        request.QuestionsPerAttempt,
        request.NavigationMode,
        request.ResultVisibility,
        request.PassingPercent,
        // A missing anti-cheat block takes the kind's preset (F10); the teacher may adjust it afterwards.
        request.AntiCheat?.Validated() ?? TestKindPreset.For(request.Kind).AntiCheat,
        request.Kind,
        request.RequireSession,
        request.AllowedNetworkIds?.Distinct().ToList() ?? []);

    /// <summary>Every network the test is restricted to must exist (F08).</summary>
    private async Task<Error?> UnknownNetworksAsync(SaveTestRequest request, CancellationToken cancellationToken)
    {
        var ids = request.AllowedNetworkIds?.Distinct().ToList() ?? [];
        if (ids.Count == 0 || await db.NamedNetworks.CountAsync(n => ids.Contains(n.Id), cancellationToken) == ids.Count)
        {
            return null;
        }

        return Error.Validation(NetworksInvalidCode, [new FieldError("allowedNetworkIds", NetworksInvalidCode)]);
    }

    private async Task<Result<TestDto>> TransitionAsync(Guid id, Action<Test> transition, string auditAction,
        CancellationToken cancellationToken)
    {
        var test = await owned.Tests(includeArchived: false).SingleOrDefaultAsync(t => t.Id == id, cancellationToken);
        if (test is null)
        {
            return NotFound;
        }

        transition(test);
        return await TransitionSavedAsync(test, auditAction, cancellationToken);
    }

    private async Task<Result<TestDto>> TransitionSavedAsync(Test test, string auditAction, CancellationToken cancellationToken)
    {
        audit.Add(auditAction, "Test", test.Id.ToString(), new { status = test.Status });
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(test.Id, cancellationToken);
    }

    private IQueryable<TestRow> Project(IQueryable<Test> tests) =>
        tests.Select(t => new TestRow
        {
            Test = t,
            QuestionCount = db.Questions.Count(q => q.TestId == t.Id && q.DrawRuleId == null),
            MaxScore = (db.Questions.Where(q => q.TestId == t.Id && q.DrawRuleId == null).Sum(q => (decimal?)q.Points) ?? 0)
                + (db.TestDrawRules.Where(r => r.TestId == t.Id).Sum(r => (decimal?)(r.Count * (r.PointsEach ?? r.ResolvedPoints ?? 0))) ?? 0),
            DrawRuleCount = db.TestDrawRules.Count(r => r.TestId == t.Id),
            DrawnQuestionCount = db.TestDrawRules.Where(r => r.TestId == t.Id).Sum(r => (int?)r.Count) ?? 0,
            AttemptCount = db.Attempts.Count(a => a.TestId == t.Id),
            NetworkIds = db.TestAllowedNetworks.Where(n => n.TestId == t.Id).Select(n => n.NetworkId).ToList(),
        });

    /// <summary>Projection row: the test plus counts computed in SQL.</summary>
    private sealed class TestRow
    {
        public required Test Test { get; init; }

        public required int QuestionCount { get; init; }

        public required decimal MaxScore { get; init; }

        public required int AttemptCount { get; init; }

        public required int DrawRuleCount { get; init; }

        public required int DrawnQuestionCount { get; init; }

        public required List<Guid> NetworkIds { get; init; }

        public TestDto ToDto() => new(
            Test.Id, Test.ModuleId, Test.Title, Test.Description, Test.Instructions,
            LanguageCodes.FromContentLanguage(Test.Language), Test.Status, Test.DurationMinutes, Test.AvailableFrom,
            Test.AvailableUntil, Test.MaxAttempts, Test.ShuffleQuestions, Test.ShuffleOptions, Test.QuestionsPerAttempt,
            Test.NavigationMode, Test.ResultVisibility, Test.PassingPercent, Test.AntiCheat, Test.AccessCodeHash is not null,
            QuestionCount, MaxScore, AttemptCount, Test.PublishedAt, Test.CreatedAt, RowVersions.Encode(Test.RowVersion),
            DrawRuleCount, DrawnQuestionCount, Test.Kind, Test.RequireSession, NetworkIds, Test.AppealWindowDays);
    }
}
