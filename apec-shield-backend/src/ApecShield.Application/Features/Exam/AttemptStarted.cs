namespace ApecShield.Application.Features.Exam;

/// <summary>Result of a successful start or resume: the response body and the cookie to set.</summary>
public sealed record AttemptStarted(AttemptSessionDto Session, ExamSessionTicket Ticket);
