using ApecShield.Domain.Common;

namespace ApecShield.Domain.Sessions;

/// <summary>A student in a session's lobby (F07); later linked to the attempt the session created or the student started.</summary>
public sealed class ExamSessionParticipant
{
    private ExamSessionParticipant()
    {
    }

    public Guid SessionId { get; private set; }

    public Guid StudentId { get; private set; }

    /// <summary>The session's test (for row-level security and lookups).</summary>
    public Guid TestId { get; private set; }

    public DateTimeOffset JoinedAt { get; private set; }

    /// <summary>Removed from the lobby by the teacher; cannot rejoin this session.</summary>
    public DateTimeOffset? KickedAt { get; private set; }

    public Guid? AttemptId { get; private set; }

    public bool IsKicked => KickedAt is not null;

    public static ExamSessionParticipant Join(ExamSession session, Guid studentId, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(session);
        return new ExamSessionParticipant
        {
            SessionId = session.Id,
            TestId = session.TestId,
            StudentId = Guard.NotEmpty(studentId, "STUDENT_ID_REQUIRED"),
            JoinedAt = now,
        };
    }

    public void Kick(DateTimeOffset now)
    {
        Guard.That(AttemptId is null, "SESSION_PARTICIPANT_STARTED", "The student has already started; end the attempt instead.",
            DomainErrorKind.Conflict);
        KickedAt ??= now;
    }

    public void LinkAttempt(Guid attemptId) => AttemptId = Guard.NotEmpty(attemptId, "ATTEMPT_ID_REQUIRED");
}
