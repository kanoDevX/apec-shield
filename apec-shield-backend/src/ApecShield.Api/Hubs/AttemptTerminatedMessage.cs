using ApecShield.Domain.Attempts;

namespace ApecShield.Api.Hubs;

/// <summary>The attempt ended on the server: <see cref="Reason"/> is the new status, <see cref="Code"/> the cause (e.g. <c>TabHidden</c>).</summary>
public sealed record AttemptTerminatedMessage(Guid AttemptId, AttemptStatus Reason, string Code);
