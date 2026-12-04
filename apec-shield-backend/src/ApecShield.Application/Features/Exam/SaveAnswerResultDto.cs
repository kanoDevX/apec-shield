namespace ApecShield.Application.Features.Exam;

/// <summary>Acknowledgement of an auto-save, stamped with server time; practice attempts also get the feedback (F10).</summary>
public sealed record SaveAnswerResultDto(int Position, DateTimeOffset SavedAt, bool Changed, PracticeFeedbackDto? Feedback = null);
