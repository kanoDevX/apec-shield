using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Features.Exam;
using ApecShield.Infrastructure.Exam;

namespace ApecShield.Infrastructure.Results;

/// <summary>Cross-cutting collaborators of the teacher's attempt controls (clock, audit, live connection state).</summary>
internal sealed class AttemptControlContext(ExamClock clock, IAuditLogger audit, IHeartbeatTracker heartbeats)
{
    public ExamClock Clock { get; } = clock;

    public IAuditLogger Audit { get; } = audit;

    public IHeartbeatTracker Heartbeats { get; } = heartbeats;
}
