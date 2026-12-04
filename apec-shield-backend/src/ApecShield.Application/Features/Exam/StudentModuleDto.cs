namespace ApecShield.Application.Features.Exam;

/// <summary>A module the student is assigned to.</summary>
public sealed record StudentModuleDto(Guid Id, string SubjectName, string Code, string TeacherName, int TestCount);
