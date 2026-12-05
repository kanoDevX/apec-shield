namespace ApecShield.Application.Features.Appeals;

/// <summary><c>Regrade</c>: only with <c>Accept</c>; sets the question's points (0 to the question's maximum).</summary>
public sealed record ResolveAppealRequest(AppealDecision Decision, string? Reply, RegradeRequest? Regrade = null);
