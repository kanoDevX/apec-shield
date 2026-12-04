using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// The window and attempt-count rules of a start (spec §6.3.1 with F09 overrides and F10 practice), shared by the
/// student's own start, "Start for everyone" and the eligibility check.
/// </summary>
internal static class StartRules
{
    public static bool IsOpen(Test test, AttemptTerms terms, DateTimeOffset now, DateTimeOffset? personalUntil) =>
        test.Status == TestStatus.Published && !test.IsArchived && terms.IsOpenAt(now, personalUntil);

    /// <summary>Attempts left; <c>null</c> = unlimited (practice).</summary>
    public static int? AttemptsLeft(Test test, AttemptTerms terms, IEnumerable<AttemptStatus> attempts) =>
        test.IsPractice ? null : Math.Max(0, terms.MaxAttempts - attempts.Count(s => s != AttemptStatus.Voided));

    public static Error? Check(Test test, AttemptTerms terms, IEnumerable<AttemptStatus> attempts, DateTimeOffset now,
        DateTimeOffset? personalUntil)
    {
        if (!IsOpen(test, terms, now, personalUntil))
        {
            return ExamErrors.TestNotAvailable;
        }

        return AttemptsLeft(test, terms, attempts) is 0 ? ExamErrors.NoAttemptsLeft : null;
    }
}
