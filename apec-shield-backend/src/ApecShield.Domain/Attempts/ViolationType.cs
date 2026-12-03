namespace ApecShield.Domain.Attempts;

/// <summary>Violation and integrity signal types (PROJECT_SPEC §6.2).</summary>
public enum ViolationType
{
    TabHidden = 0,
    WindowBlur = 1,
    FullscreenExit = 2,
    PageUnload = 3,
    MultipleSessions = 4,
    HeartbeatLost = 5,
    ExtendedDisplay = 6,
    BlockedShortcut = 7,
    ClipboardAttempt = 8,
    ClientTampering = 9,
    DevToolsSuspected = 10,
    BriefFocusLoss = 11,
    NetworkNotAllowed = 12,
    NetworkChanged = 13,
    AnswerTooFast = 14,
    UnservedQuestionAnswer = 15,
    ClockDrift = 16,
}
