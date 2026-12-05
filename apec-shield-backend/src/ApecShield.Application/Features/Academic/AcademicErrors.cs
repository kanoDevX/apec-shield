namespace ApecShield.Application.Features.Academic;

public static class AcademicErrors
{
    public const string YearNotFoundCode = "ACADEMIC_YEAR_NOT_FOUND";
    public const string YearNameTakenCode = "ACADEMIC_YEAR_NAME_TAKEN";
    public const string YearInUseCode = "ACADEMIC_YEAR_IN_USE";
    public const string SemesterNotFoundCode = "SEMESTER_NOT_FOUND";
    public const string SemesterOutsideYearCode = "SEMESTER_OUTSIDE_YEAR";
    public const string SemesterInUseCode = "SEMESTER_IN_USE";
    public const string NoSemesterCode = "MODULE_SEMESTER_REQUIRED";
}
