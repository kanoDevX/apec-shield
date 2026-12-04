using ApecShield.Domain.Attempts;

namespace ApecShield.Api.Hubs;

/// <summary>A violation cost a warning (<c>WarnThenTerminate</c> mode); the next one beyond <see cref="WarningsLeft"/> ends the attempt.</summary>
public sealed record ExamWarningMessage(Guid AttemptId, ViolationType Type, int WarningsLeft);
