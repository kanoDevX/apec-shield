namespace ApecShield.Application.Common.Abstractions;

/// <summary>Role names used in claims, policies and SQL Server session context.</summary>
public static class Roles
{
    public const string Admin = "Admin";
    public const string Teacher = "Teacher";
    public const string Student = "Student";

    /// <summary>Background services. Never assigned to a user account.</summary>
    public const string System = "System";
}
