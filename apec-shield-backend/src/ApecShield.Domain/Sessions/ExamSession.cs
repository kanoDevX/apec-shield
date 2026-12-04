using ApecShield.Domain.Common;

namespace ApecShield.Domain.Sessions;

/// <summary>
/// A classroom sitting of a test (F07): students join with a rotating PIN shown on the projector, the teacher starts
/// everyone at once, may pause the whole room and closes the session. The PIN secret is stored protected by the
/// application (it never leaves the server); the PIN itself is computed per 30-second step.
/// </summary>
public sealed class ExamSession : Entity, IAuditable
{
    public const int MaxLateJoinCutoffMinutes = 60;
    public const string NotInStatusCode = "SESSION_INVALID_TRANSITION";

    private ExamSession()
    {
        Room = string.Empty;
        PinSecret = [];
    }

    public Guid TestId { get; private set; }

    public Guid TeacherId { get; private set; }

    public string Room { get; private set; }

    public ExamSessionStatus Status { get; private set; }

    /// <summary>The 160-bit PIN secret, protected by the application's data-protection keys.</summary>
    public byte[] PinSecret { get; private set; }

    public int LateJoinCutoffMinutes { get; private set; }

    public LateJoinTimeMode LateJoinTimeMode { get; private set; }

    public DateTimeOffset? StartedAt { get; private set; }

    public bool IsPaused { get; private set; }

    public DateTimeOffset? PausedAt { get; private set; }

    public DateTimeOffset? ClosedAt { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public byte[] RowVersion { get; private set; } = [];

    public static ExamSession Create(Guid testId, Guid teacherId, string room, int lateJoinCutoffMinutes,
        LateJoinTimeMode lateJoinTimeMode, byte[] protectedPinSecret)
    {
        ArgumentNullException.ThrowIfNull(protectedPinSecret);
        Guard.That(lateJoinCutoffMinutes is >= 0 and <= MaxLateJoinCutoffMinutes, "SESSION_LATE_JOIN_CUTOFF_INVALID");
        Guard.That(Enum.IsDefined(lateJoinTimeMode), "SESSION_LATE_JOIN_MODE_INVALID");
        Guard.That(protectedPinSecret.Length > 0, "SESSION_PIN_SECRET_REQUIRED");
        return new ExamSession
        {
            TestId = Guard.NotEmpty(testId, "TEST_ID_REQUIRED"),
            TeacherId = Guard.NotEmpty(teacherId, "TEACHER_ID_REQUIRED"),
            Room = Guard.NotBlank(room, "SESSION_ROOM_INVALID", DomainLimits.Room),
            Status = ExamSessionStatus.Lobby,
            PinSecret = protectedPinSecret,
            LateJoinCutoffMinutes = lateJoinCutoffMinutes,
            LateJoinTimeMode = lateJoinTimeMode,
        };
    }

    /// <summary>Whether a student may still join at <paramref name="now"/>: in the lobby, or running and before the cutoff.</summary>
    public bool AcceptsJoins(DateTimeOffset now) =>
        Status == ExamSessionStatus.Lobby
        || (Status == ExamSessionStatus.Running && StartedAt is { } started && now <= started.AddMinutes(LateJoinCutoffMinutes));

    /// <summary>"Start for everyone".</summary>
    public void Start(DateTimeOffset now)
    {
        Ensure(Status == ExamSessionStatus.Lobby, "Only a session in the lobby can be started.");
        Status = ExamSessionStatus.Running;
        StartedAt = now;
    }

    /// <summary>Emergency pause of the whole room: timers frozen, questions hidden, no violations counted.</summary>
    public void Pause(DateTimeOffset now)
    {
        Ensure(Status == ExamSessionStatus.Running && !IsPaused, "Only a running session can be paused.");
        IsPaused = true;
        PausedAt = now;
    }

    public void Resume()
    {
        Ensure(Status == ExamSessionStatus.Running && IsPaused, "The session is not paused.");
        IsPaused = false;
        PausedAt = null;
    }

    /// <summary>No more joins. Running attempts continue to their deadline (a paused session is resumed first).</summary>
    public void Close(DateTimeOffset now)
    {
        Ensure(Status != ExamSessionStatus.Closed && !IsPaused, "Resume a paused session before closing it.");
        Status = ExamSessionStatus.Closed;
        ClosedAt = now;
    }

    private static void Ensure(bool condition, string message) =>
        Guard.That(condition, NotInStatusCode, message, DomainErrorKind.Conflict);
}
