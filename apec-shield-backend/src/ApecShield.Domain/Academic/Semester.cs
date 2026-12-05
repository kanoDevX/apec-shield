using ApecShield.Domain.Common;

namespace ApecShield.Domain.Academic;

/// <summary>
/// A semester of an academic year (F14). Every module belongs to one. Archiving a semester archives its modules:
/// they become read-only but stay in reports.
/// </summary>
public sealed class Semester : Entity, IAuditable
{
    public const string DatesInvalidCode = "SEMESTER_DATES_INVALID";
    public const string ArchivedCode = "SEMESTER_ARCHIVED";

    private Semester()
    {
        Name = string.Empty;
    }

    public Guid AcademicYearId { get; private set; }

    public SemesterTerm Term { get; private set; }

    public string Name { get; private set; }

    public DateOnly StartsOn { get; private set; }

    public DateOnly EndsOn { get; private set; }

    public bool IsArchived { get; private set; }

    public DateTimeOffset? ArchivedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public static Semester Create(Guid academicYearId, SemesterTerm term, string name, DateOnly startsOn, DateOnly endsOn)
    {
        var semester = new Semester { AcademicYearId = Guard.NotEmpty(academicYearId, "SEMESTER_YEAR_REQUIRED") };
        semester.Update(term, name, startsOn, endsOn);
        return semester;
    }

    public static Semester Seed(Guid id, Guid academicYearId, SemesterTerm term, string name, DateOnly startsOn, DateOnly endsOn)
    {
        var semester = Create(academicYearId, term, name, startsOn, endsOn);
        semester.Id = id;
        return semester;
    }

    public void Update(SemesterTerm term, string name, DateOnly startsOn, DateOnly endsOn)
    {
        Guard.That(!IsArchived, ArchivedCode, "The semester is archived.", DomainErrorKind.Conflict);
        Guard.That(Enum.IsDefined(term), "SEMESTER_TERM_INVALID");
        Guard.That(startsOn < endsOn, DatesInvalidCode, "The semester must start before it ends.");
        Term = term;
        Name = Guard.NotBlank(name, "SEMESTER_NAME_INVALID", DomainLimits.SemesterName);
        StartsOn = startsOn;
        EndsOn = endsOn;
    }

    public void Archive(DateTimeOffset now)
    {
        Guard.That(!IsArchived, ArchivedCode, "The semester is already archived.", DomainErrorKind.Conflict);
        IsArchived = true;
        ArchivedAt = now;
    }

    public bool Contains(DateOnly day) => day >= StartsOn && day <= EndsOn;
}
