namespace ApecShield.Domain.Tests;

/// <summary>Starting values for a new test of a kind (F10); the teacher may change them afterwards.</summary>
public sealed record TestKindPreset(
    TestKind Kind,
    AntiCheatSettings AntiCheat,
    int MaxAttempts,
    ResultVisibility ResultVisibility,
    bool AllowsSessionsAndNetworks)
{
    /// <summary>Attempts a practice test allows; the limit is not enforced, it only fills the setting.</summary>
    public const int PracticeAttempts = 10;

    public static TestKindPreset For(TestKind kind) => kind switch
    {
        TestKind.Quiz => new(kind,
            AntiCheatSettings.Default with { ViolationMode = ViolationMode.WarnThenTerminate, MaxWarnings = 2 },
            MaxAttempts: 1, ResultVisibility.ScoreAndReview, AllowsSessionsAndNetworks: true),
        TestKind.Practice => new(kind,
            AntiCheatSettings.Default with
            {
                RequireFullscreen = false,
                BlockClipboard = false,
                BlurToleranceMs = 0,
                ShowViolationRulesBeforeStart = false,
            },
            MaxAttempts: PracticeAttempts, ResultVisibility.ScoreAndReview, AllowsSessionsAndNetworks: false),
        _ => new(TestKind.Exam, AntiCheatSettings.Default, MaxAttempts: 1, ResultVisibility.ScoreOnly, AllowsSessionsAndNetworks: true),
    };

    public static IReadOnlyList<TestKindPreset> All { get; } = [For(TestKind.Exam), For(TestKind.Quiz), For(TestKind.Practice)];
}
