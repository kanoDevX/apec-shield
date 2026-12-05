using ApecShield.Domain.Common;

namespace ApecShield.Domain.Academic;

/// <summary>An academic year, e.g. "2026–2027" (F14). Managed by Admin.</summary>
public sealed class AcademicYear : Entity, IAuditable
{
    public const string DatesInvalidCode = "ACADEMIC_YEAR_DATES_INVALID";

    private AcademicYear()
    {
        Name = string.Empty;
    }

    public string Name { get; private set; }

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public static AcademicYear Create(string name, DateOnly startsOn, DateOnly endsOn)
    {
        var year = new AcademicYear();
        year.Update(name, startsOn, endsOn);
        return year;
    }

    /// <summary>The well-known year the migration creates for modules that existed before semesters (F14).</summary>
    public static AcademicYear Seed(Guid id, string name, DateOnly startsOn, DateOnly endsOn)
    {
        var year = Create(name, startsOn, endsOn);
        year.Id = id;
        return year;
    }

    public void Update(string name, DateOnly startsOn, DateOnly endsOn)
    {
        Guard.That(startsOn < endsOn, DatesInvalidCode, "The year must start before it ends.");
        Guard.That(endsOn.DayNumber - startsOn.DayNumber <= 400, DatesInvalidCode, "An academic year is at most 400 days long.");
        Name = Guard.NotBlank(name, "ACADEMIC_YEAR_NAME_INVALID", DomainLimits.AcademicYearName);
        StartsOn = startsOn;
        EndsOn = endsOn;
    }

    public bool Covers(DateOnly startsOn, DateOnly endsOn) => startsOn >= StartsOn && endsOn <= EndsOn;
}
