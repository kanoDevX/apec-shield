namespace ApecShield.Application.Features.Gradebook;

/// <summary><c>GET /me/gradebook</c>: the caller's modules with published items only.</summary>
public sealed record StudentGradebookDto(IReadOnlyList<StudentModuleGradesDto> Modules);
