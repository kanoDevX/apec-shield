using ApecShield.Domain.Questions.Answers;

namespace ApecShield.Application.Features.Exam;

/// <summary>Body of <c>PUT /me/attempts/{id}/questions/{position}/answer</c>; ids are the attempt's opaque ids.</summary>
public sealed record SaveAnswerRequest(QuestionAnswer? Answer, DateTimeOffset? ClientSentAt);
