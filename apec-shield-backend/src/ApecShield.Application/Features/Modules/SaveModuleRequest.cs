namespace ApecShield.Application.Features.Modules;

/// <remarks>
/// <c>RowVersion</c>: Required on update (optimistic concurrency); ignored on create.<br/>
/// </remarks>
public sealed record SaveModuleRequest(string SubjectName, string Code, string? Description, string? RowVersion = null);
