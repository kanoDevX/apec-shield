namespace ApecShield.Application.Features.Exam;

/// <summary>Acknowledgement of an auto-save, stamped with server time.</summary>
public sealed record SaveAnswerResultDto(int Position, DateTimeOffset SavedAt, bool Changed);
