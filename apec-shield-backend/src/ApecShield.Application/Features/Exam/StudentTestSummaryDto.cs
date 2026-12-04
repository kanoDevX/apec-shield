using ApecShield.Domain.Common;
using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Exam;

/// <summary>One row of the student's test list.</summary>
public sealed record StudentTestSummaryDto(
    Guid Id,
    Guid ModuleId,
    string ModuleName,
    string Title,
    ContentLanguage Language,
    int DurationMinutes,
    DateTimeOffset AvailableFrom,
    DateTimeOffset AvailableUntil,
    StudentTestState State,
    int AttemptsUsed,
    int AttemptsAllowed,
    Guid? ActiveAttemptId,
    TestKind Kind = TestKind.Exam);
