namespace ApecShield.Application.Features.Modules;

/// <remarks>
/// <c>RemoveDeparted</c>: Sync only: also unassign students who have left the group (and were added from it).<br/>
/// <c>DryRun</c>: Sync only: report what would change without saving (the confirm step of the UI).<br/>
/// </remarks>
public sealed record GroupAssignmentRequest(Guid GroupId, bool RemoveDeparted = false, bool DryRun = false);
