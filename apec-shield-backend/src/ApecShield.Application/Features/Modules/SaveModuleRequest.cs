namespace ApecShield.Application.Features.Modules;

/// <remarks>
/// <c>RowVersion</c>: Required on update (optimistic concurrency); ignored on create.<br/>
/// <c>SemesterId</c>: the module's semester (F14); omitted on create = the current semester, on update = unchanged.<br/>
/// </remarks>
public sealed record SaveModuleRequest(string SubjectName, string Code, string? Description, string? RowVersion = null, Guid? SemesterId = null);
