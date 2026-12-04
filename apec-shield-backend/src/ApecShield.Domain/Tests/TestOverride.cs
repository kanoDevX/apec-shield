using ApecShield.Domain.Common;

namespace ApecShield.Domain.Tests;

/// <summary>
/// A teacher's exception to a test's settings for one student or one group (F09): another window, another duration
/// and/or extra attempts. A reason is required. A student's own override wins over their group's, field by field.
/// </summary>
public sealed class TestOverride : Entity, IAuditable
{
    public const int MaxExtraAttempts = 10;
    public const string TargetInvalidCode = "OVERRIDE_TARGET_INVALID";

    private TestOverride()
    {
        Reason = string.Empty;
    }

    public Guid TestId { get; private set; }

    public Guid? StudentId { get; private set; }

    public Guid? GroupId { get; private set; }

    public DateTimeOffset? AvailableFrom { get; private set; }

    public DateTimeOffset? AvailableUntil { get; private set; }

    public int? DurationMinutes { get; private set; }

    public int? ExtraAttempts { get; private set; }

    public string Reason { get; private set; }

    public Guid UpdatedBy { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public static TestOverride Create(Guid testId, Guid? studentId, Guid? groupId, TestOverrideTerms terms, Guid teacherId)
    {
        Guard.That((studentId is null) != (groupId is null), TargetInvalidCode, "Choose a student or a group.");
        Guard.That(studentId != Guid.Empty && groupId != Guid.Empty, TargetInvalidCode);
        var created = new TestOverride
        {
            TestId = Guard.NotEmpty(testId, "TEST_ID_REQUIRED"),
            StudentId = studentId,
            GroupId = groupId,
        };
        created.Update(terms, teacherId);
        return created;
    }

    public void Update(TestOverrideTerms terms, Guid teacherId)
    {
        ArgumentNullException.ThrowIfNull(terms);
        Guard.That(terms.AvailableFrom is null || terms.AvailableUntil is null || terms.AvailableUntil > terms.AvailableFrom,
            "OVERRIDE_WINDOW_INVALID");
        Guard.That(terms.DurationMinutes is null or (>= 1 and <= DomainLimits.MaxDurationMinutes), "OVERRIDE_DURATION_INVALID");
        Guard.That(terms.ExtraAttempts is null or (>= 1 and <= MaxExtraAttempts), "OVERRIDE_EXTRA_ATTEMPTS_INVALID");
        Guard.That(terms.AvailableFrom is not null || terms.AvailableUntil is not null || terms.DurationMinutes is not null
            || terms.ExtraAttempts is not null, "OVERRIDE_EMPTY", "The override changes nothing.");
        AvailableFrom = terms.AvailableFrom;
        AvailableUntil = terms.AvailableUntil;
        DurationMinutes = terms.DurationMinutes;
        ExtraAttempts = terms.ExtraAttempts;
        Reason = Guard.NotBlank(terms.Reason, "OVERRIDE_REASON_REQUIRED", DomainLimits.Reason);
        UpdatedBy = Guard.NotEmpty(teacherId, "TEACHER_ID_REQUIRED");
    }
}
