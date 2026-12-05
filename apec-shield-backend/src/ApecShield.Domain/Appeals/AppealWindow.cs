using ApecShield.Domain.Common;

namespace ApecShield.Domain.Appeals;

/// <summary>
/// The period in which a student may appeal (F13): <c>AppealWindowDays</c> days from the moment the review became
/// visible to them, i.e. the later of the attempt's end and the end of the test window. 0 days disables appeals.
/// </summary>
public static class AppealWindow
{
    public const int DefaultDays = 3;
    public const string ClosedCode = "APPEAL_WINDOW_CLOSED";
    public const string DisabledCode = "APPEALS_DISABLED";

    public static DateTimeOffset ClosesAt(DateTimeOffset attemptEnded, DateTimeOffset testWindowEnd, int days) =>
        (attemptEnded > testWindowEnd ? attemptEnded : testWindowEnd).AddDays(days);

    public static void EnsureValidDays(int days) =>
        Guard.That(days is >= 0 and <= DomainLimits.MaxAppealWindowDays, "TEST_APPEAL_WINDOW_INVALID",
            $"The appeal window is 0 to {DomainLimits.MaxAppealWindowDays} days.");
}
