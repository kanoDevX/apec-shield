namespace ApecShield.Application.Features.Modules;

/// <summary>An active teacher, as offered when a module owner adds a co-teacher (F15).</summary>
public sealed record TeacherLookupDto(Guid Id, string FullName, string UserName);
