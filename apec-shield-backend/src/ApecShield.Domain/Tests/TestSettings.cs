using ApecShield.Domain.Common;

namespace ApecShield.Domain.Tests;

/// <summary>Editable settings of a test (everything except its questions and status).</summary>
public sealed record TestSettings(
    string Title,
    ContentLanguage Language,
    int DurationMinutes,
    DateTimeOffset AvailableFrom,
    DateTimeOffset AvailableUntil,
    string? Description = null,
    string? Instructions = null,
    int MaxAttempts = 1,
    bool ShuffleQuestions = true,
    bool ShuffleOptions = true,
    int? QuestionsPerAttempt = null,
    NavigationMode NavigationMode = NavigationMode.Free,
    ResultVisibility ResultVisibility = ResultVisibility.ScoreOnly,
    decimal PassingPercent = 50,
    AntiCheatSettings? AntiCheat = null,
    TestKind Kind = TestKind.Exam,
    bool RequireSession = false,
    IReadOnlyList<Guid>? AllowedNetworkIds = null);
