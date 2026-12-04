using System.Text.Json;
using ApecShield.Application.Common.Text;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using Microsoft.Extensions.Caching.Memory;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Server-detected, log-only signals for the AI analysis (spec §6.2): answers saved too fast for a
/// long question, answers for a question that is not open, a client clock far from server time and a
/// change of network or browser. Repeated clock / network signals are reported once per attempt.
/// </summary>
internal sealed class ServerSignals(IMemoryCache cache, IRichTextSanitizer sanitizer)
{
    public static readonly TimeSpan MaxClockDrift = TimeSpan.FromMinutes(2);
    private static readonly TimeSpan MinAnswerTime = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan Remember = TimeSpan.FromHours(12);
    private const int LongQuestionWords = 30;

    public List<ViolationReport> ForAnswer(Guid attemptId, Question question, QuestionVisit? openVisit, DateTimeOffset now,
        DateTimeOffset? clientSentAt)
    {
        ArgumentNullException.ThrowIfNull(question);
        var reports = new List<ViolationReport>(2);
        if (openVisit is null || openVisit.QuestionId != question.Id)
        {
            reports.Add(new ViolationReport(ViolationType.UnservedQuestionAnswer, clientSentAt,
                DetailsJson: Json(new { questionId = question.Id })));
        }
        else if (now - openVisit.EnteredAt < MinAnswerTime && WordCount(question.Text) > LongQuestionWords)
        {
            reports.Add(new ViolationReport(ViolationType.AnswerTooFast, clientSentAt,
                DetailsJson: Json(new { questionId = question.Id, elapsedMs = (int)(now - openVisit.EnteredAt).TotalMilliseconds })));
        }

        if (ForClock(attemptId, clientSentAt, now) is { } drift)
        {
            reports.Add(drift);
        }

        return reports;
    }

    public ViolationReport? ForClock(Guid attemptId, DateTimeOffset? clientTime, DateTimeOffset now)
    {
        if (clientTime is not { } client || (client - now).Duration() <= MaxClockDrift || !FirstTime($"drift:{attemptId:N}"))
        {
            return null;
        }

        return new ViolationReport(ViolationType.ClockDrift, client,
            DetailsJson: Json(new { driftSeconds = (int)(client - now).TotalSeconds }));
    }

    public ViolationReport? ForNetwork(Attempt attempt, ExamCaller caller)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(caller);
        var userAgent = Truncate(caller.UserAgent);
        var ipChanged = caller.IpHash is not null && attempt.StartIpHash is not null
            && !string.Equals(caller.IpHash, attempt.StartIpHash, StringComparison.Ordinal);
        var agentChanged = userAgent is not null && attempt.StartUserAgent is not null
            && !string.Equals(userAgent, attempt.StartUserAgent, StringComparison.Ordinal);
        if ((!ipChanged && !agentChanged)
            || !FirstTime($"net:{attempt.Id:N}:{caller.IpHash}:{userAgent?.GetHashCode(StringComparison.Ordinal)}"))
        {
            return null;
        }

        return new ViolationReport(ViolationType.NetworkChanged, DetailsJson: Json(new { ipChanged, agentChanged }));
    }

    private int WordCount(string html) =>
        sanitizer.ToPlainText(html).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length;

    private bool FirstTime(string key)
    {
        if (cache.TryGetValue(key, out _))
        {
            return false;
        }

        cache.Set(key, true, Remember);
        return true;
    }

    private static string? Truncate(string? value) =>
        value is { Length: > DomainLimits.UserAgent } ? value[..DomainLimits.UserAgent] : value;

    private static string Json(object value) => JsonSerializer.Serialize(value);
}
