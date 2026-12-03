namespace ApecShield.Application.Features.Questions;

public sealed record TeacherOptionDto(Guid Id, string Text, bool IsCorrect, int OrderIndex);
