using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Exam;

/// <summary>
/// The anti-cheat rules of a test as shown before the start and enforced by the exam client.
/// <see cref="EndingActions"/> lists the actions that end the test (or cost a warning).
/// </summary>
public sealed record ExamRulesDto(
    ViolationMode ViolationMode,
    int MaxWarnings,
    bool RequireFullscreen,
    int BlurToleranceMs,
    bool BlockClipboard,
    bool BlockExtendedDisplay,
    int HeartbeatTimeoutSeconds,
    int HeartbeatIntervalSeconds,
    bool MustAcknowledgeRules,
    IReadOnlyList<ViolationType> EndingActions,
    TestKind Kind = TestKind.Exam);
