using ApecShield.Application.Common.Options;
using ApecShield.Domain.Attempts;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Exam;

/// <summary>Server time and the exam timing constants (the client clock is never trusted).</summary>
internal sealed class ExamClock(TimeProvider time, IOptions<ExamOptions> options)
{
    public DateTimeOffset Now => time.GetUtcNow();

    public ExamOptions Options => options.Value;

    /// <summary>Network grace after the deadline for in-flight requests.</summary>
    public TimeSpan Grace => TimeSpan.FromSeconds(options.Value.DeadlineGraceSeconds);

    public bool IsPastDeadline(Attempt attempt, DateTimeOffset now) => attempt.IsPastDeadline(now, Grace);
}
