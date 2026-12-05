namespace ApecShield.Domain.Academic;

/// <summary>
/// Reference rows the BE13 migration creates: the year and semester that modules created before semesters
/// existed are assigned to, and the default Kazakhstan grading scale.
/// </summary>
public static class AcademicDefaults
{
    public static readonly Guid AcademicYearId = new("6f3c2b1a-0d4e-4b7a-9c58-2e1f00a1b301");

    public static readonly Guid SemesterId = new("6f3c2b1a-0d4e-4b7a-9c58-2e1f00a1b302");

    public static readonly Guid GradingScaleId = new("6f3c2b1a-0d4e-4b7a-9c58-2e1f00a1b303");

    public const string AcademicYearName = "2026–2027";

    public const string SemesterName = "Autumn 2026";

    public static readonly DateOnly YearStartsOn = new(2026, 9, 1);

    public static readonly DateOnly YearEndsOn = new(2027, 6, 30);

    public static readonly DateOnly SemesterEndsOn = new(2027, 1, 31);
}
