using ApecShield.Domain.Sessions;

namespace ApecShield.Application.Features.Sessions;

/// <summary>
/// Opens a classroom session (F07). <c>RequireSession</c> makes the session the only way to start the test.
/// <c>LateJoinCutoffMinutes</c> (0–60): how long after "Start for everyone" students may still join.
/// </summary>
public sealed record CreateExamSessionRequest(
    string Room,
    int LateJoinCutoffMinutes = 10,
    bool RequireSession = true,
    LateJoinTimeMode LateJoinTimeMode = LateJoinTimeMode.FromSessionStart);
