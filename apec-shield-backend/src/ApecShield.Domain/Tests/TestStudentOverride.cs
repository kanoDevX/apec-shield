using ApecShield.Domain.Common;

namespace ApecShield.Domain.Tests;

/// <summary>
/// Personal exceptions for one student on one test, created when a teacher grants a new attempt after a
/// terminated or timed-out one. The voided attempt no longer counts towards <see cref="Test.MaxAttempts"/>;
/// this row extends the student's window so the new attempt can still be started, and carries extra
/// minutes for it.
/// </summary>
public sealed class TestStudentOverride
{
    public const int MaxExtraMinutes = 240;

    private TestStudentOverride()
    {
    }

    public Guid TestId { get; private set; }

    public Guid StudentId { get; private set; }

    /// <summary>How many new attempts teachers granted in total (reporting; voiding frees the slot).</summary>
    public int ExtraAttemptsGranted { get; private set; }

    /// <summary>Extra minutes added to the next attempt the student starts; consumed on start.</summary>
    public int ExtraMinutes { get; private set; }

    /// <summary>Personal window end; the later of this and the test's own window applies.</summary>
    public DateTimeOffset? AvailableUntil { get; private set; }

    public Guid UpdatedBy { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static TestStudentOverride Create(Guid testId, Guid studentId) => new()
    {
        TestId = Guard.NotEmpty(testId, "TEST_ID_REQUIRED"),
        StudentId = Guard.NotEmpty(studentId, "STUDENT_ID_REQUIRED"),
    };

    public void GrantAttempt(Guid teacherId, int extraMinutes, DateTimeOffset availableUntil, DateTimeOffset now)
    {
        Guard.That(extraMinutes is >= 0 and <= MaxExtraMinutes, "RESTORE_EXTRA_MINUTES_INVALID");
        ExtraAttemptsGranted++;
        ExtraMinutes = extraMinutes;
        AvailableUntil = AvailableUntil is { } current && current > availableUntil ? current : availableUntil;
        UpdatedBy = Guard.NotEmpty(teacherId, "TEACHER_ID_REQUIRED");
        UpdatedAt = now;
    }

    /// <summary>Called when the student starts the granted attempt; returns the extra minutes to apply.</summary>
    public int ConsumeExtraMinutes()
    {
        var minutes = ExtraMinutes;
        ExtraMinutes = 0;
        return minutes;
    }
}
