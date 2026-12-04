using ApecShield.Domain.Sessions;

namespace ApecShield.Infrastructure.Sessions;

/// <summary>A student's place in a classroom session (tracked: the participant later gets the attempt id).</summary>
internal sealed record SessionSeat(ExamSession Session, ExamSessionParticipant Participant);
