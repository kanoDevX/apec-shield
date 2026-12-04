using ApecShield.Domain.Common;
using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Exam;

/// <summary>
/// Returned when an attempt starts or resumes. The exam session token is <b>not</b> part of it: it
/// travels only in the HttpOnly <c>as_exam</c> cookie.
/// </summary>
public sealed record AttemptSessionDto(
    Guid AttemptId,
    DateTimeOffset DeadlineAt,
    DateTimeOffset ServerNow,
    int QuestionCount,
    NavigationMode NavigationMode,
    ExamRulesDto AntiCheat,
    ContentLanguage Language,
    string WatermarkText,
    bool Resumed);
