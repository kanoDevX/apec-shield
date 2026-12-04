using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;

namespace ApecShield.Infrastructure.Exam;

/// <summary>An attempt (tracked, with its questions) and its test (read-only), after the session checks.</summary>
internal sealed record ExamContext(Attempt Attempt, Test Test);
