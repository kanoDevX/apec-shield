using ApecShield.Domain.Integrity;

namespace ApecShield.Application.Features.Results;

/// <summary>Body of <c>PUT /attempts/{id}/integrity-verdict</c>: <c>Cleared</c> or <c>Confirmed</c>, plus a note.</summary>
public sealed record IntegrityVerdictRequest(TeacherVerdict Verdict, string? Note);
