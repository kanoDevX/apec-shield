using ApecShield.Domain.Common;
using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Exam;

/// <summary>Pre-exam information: everything the student needs to decide to start, nothing about the questions.</summary>
public sealed record StudentTestDetailsDto(
    Guid Id,
    string ModuleName,
    string Title,
    string? Description,
    string? Instructions,
    ContentLanguage Language,
    int DurationMinutes,
    DateTimeOffset AvailableFrom,
    DateTimeOffset AvailableUntil,
    int QuestionCount,
    NavigationMode NavigationMode,
    bool RequiresAccessCode,
    StudentTestState State,
    int AttemptsUsed,
    int AttemptsAllowed,
    Guid? ActiveAttemptId,
    ExamRulesDto Rules,
    TestKind Kind = TestKind.Exam,
    bool RequiresSession = false);
