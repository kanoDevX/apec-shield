using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Tests;

/// <summary>A test as the owning teacher sees it (settings, state and counts; questions separately).</summary>
public sealed record TestDto(
    Guid Id,
    Guid ModuleId,
    string Title,
    string? Description,
    string? Instructions,
    string Language,
    TestStatus Status,
    int DurationMinutes,
    DateTimeOffset AvailableFrom,
    DateTimeOffset AvailableUntil,
    int MaxAttempts,
    bool ShuffleQuestions,
    bool ShuffleOptions,
    int? QuestionsPerAttempt,
    NavigationMode NavigationMode,
    ResultVisibility ResultVisibility,
    decimal PassingPercent,
    AntiCheatSettings AntiCheat,
    bool HasAccessCode,
    int QuestionCount,
    decimal MaxScore,
    int AttemptCount,
    DateTimeOffset? PublishedAt,
    DateTimeOffset CreatedAt,
    string RowVersion,
    int DrawRuleCount = 0,
    int DrawnQuestionCount = 0,
    TestKind Kind = TestKind.Exam,
    bool RequireSession = false,
    IReadOnlyList<Guid>? AllowedNetworkIds = null,
    int AppealWindowDays = 3);
