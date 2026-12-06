using ApecShield.Domain.Common;

namespace ApecShield.Domain.Accommodations;

/// <summary>
/// A student's standing accommodation (F09), set by Admin: more time on every Exam and Quiz, as a multiplier and/or
/// extra minutes. Teachers see the effect; the note is for Admin only.
/// </summary>
public sealed class StudentAccommodation
{
    public const decimal MinMultiplier = 1.0m;
    public const decimal MaxMultiplier = 3.0m;
    public const int MaxExtraMinutes = 240;

    private StudentAccommodation()
    {
    }

    public Guid StudentId { get; private set; }

    /// <summary>1.0–3.0, two decimals (1.5 = +50 %).</summary>
    [PersonalData(Purpose = "Exam accommodation (extra time; no medical details)", Retention = "while the accommodation applies")]
    public decimal? TimeMultiplier { get; private set; }

    public int? ExtraMinutes { get; private set; }

    [PersonalData(Purpose = "Exam accommodation note for the Admin (no medical details)", Retention = "while the accommodation applies")]
    public string? Note { get; private set; }

    public Guid UpdatedBy { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public static StudentAccommodation Create(Guid studentId) => new()
    {
        StudentId = Guard.NotEmpty(studentId, "STUDENT_ID_REQUIRED"),
    };

    public void Set(decimal? timeMultiplier, int? extraMinutes, string? note, Guid adminId, DateTimeOffset now)
    {
        Guard.That(timeMultiplier is null or (>= MinMultiplier and <= MaxMultiplier) && (timeMultiplier is null || decimal.Round(timeMultiplier.Value, 2) == timeMultiplier),
            "ACCOMMODATION_MULTIPLIER_INVALID");
        Guard.That(extraMinutes is null or (>= 0 and <= MaxExtraMinutes), "ACCOMMODATION_EXTRA_MINUTES_INVALID");
        Guard.That(timeMultiplier is not null || extraMinutes is not null, "ACCOMMODATION_EMPTY",
            "Set a time multiplier or extra minutes.");
        TimeMultiplier = timeMultiplier;
        ExtraMinutes = extraMinutes;
        Note = Guard.Optional(note, "ACCOMMODATION_NOTE_INVALID", DomainLimits.AccommodationNote);
        UpdatedBy = Guard.NotEmpty(adminId, "ADMIN_ID_REQUIRED");
        UpdatedAt = now;
    }
}
