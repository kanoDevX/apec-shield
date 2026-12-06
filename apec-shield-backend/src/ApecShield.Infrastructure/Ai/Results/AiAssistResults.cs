using System.Text.Json;
using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai.Results;

/// <summary>
/// Validates and stores the results of the BE15 jobs (system scope). Like <see cref="AiResultParser"/>, anything out of
/// range or any unknown ref makes the whole result invalid; AI-written text is reduced to plain text and cut to size.
/// Each method returns the number of rows created, or −1 when the result is invalid.
/// </summary>
internal sealed class AiAssistResults(ApecShieldDbContext db, IAiTextSanitizer text)
{
    public const int MaxIssues = 50;
    public const int MaxIssueText = 500;
    public const int MaxJustification = 600;
    public const int MaxQuote = 300;
    public const int MaxCriterion = 200;
    public const int MaxRubricMatches = 20;
    public const int MaxFlags = 10;

    private static readonly HashSet<string> Severities = new(["Low", "Medium", "High"], StringComparer.Ordinal);

    public static bool Handles(AiJobType type) =>
        type is AiJobType.QuestionGeneration or AiJobType.Translation or AiJobType.QualityReview or AiJobType.EssayAssist
            or AiJobType.CalculatedVariants;

    public Task<int> CompleteAsync(AiJob job, JsonElement result, string? model, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Type switch
        {
            AiJobType.QuestionGeneration => Task.FromResult(Generation(job, result, model, now)),
            AiJobType.Translation => TranslationAsync(job, result, model, now, cancellationToken),
            AiJobType.QualityReview => Task.FromResult(Quality(job, result, model, now)),
            AiJobType.EssayAssist => EssaysAsync(job, result, model, now, cancellationToken),
            _ => Task.FromResult(Calculated(job, result, model, now)),
        };
    }

    private static int Generation(AiJob job, JsonElement result, string? model, DateTimeOffset now)
    {
        if (AiResultParser.ParseDraft(result) is not { } draft || draft.Questions.Count > AiGenerateRequest.MaxCount
            || draft.Questions.Any(q => q.Type == QuestionType.Calculated))
        {
            return -1;
        }

        job.Complete(JsonSerializer.Serialize(draft, AiJson.Options), model, now);
        return 0;
    }

    private async Task<int> TranslationAsync(AiJob job, JsonElement result, string? model, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (AiResultParser.ParseDraft(result) is not { } draft)
        {
            return -1;
        }

        var map = PseudonymMap.Parse(job.PseudonymMapJson);
        var ids = new List<Guid>(draft.Questions.Count);
        foreach (var question in draft.Questions)
        {
            if (!map.TryResolve(question.ClientRef, PseudonymKind.Question, out var id) || ids.Contains(id))
            {
                return -1;
            }

            ids.Add(id);
        }

        var originals = await db.Questions.AsNoTracking().Include(q => q.Options).Where(q => ids.Contains(q.Id))
            .ToDictionaryAsync(q => q.Id, cancellationToken);
        if (originals.Count != ids.Count)
        {
            return -1;
        }

        var questions = draft.Questions.Select((q, i) => TranslationMerge.Merge(q, originals[ids[i]])).ToList();
        var warnings = new List<string>(draft.Warnings ?? []);
        if (ids.Count < map.Count)
        {
            warnings.Add("QUESTIONS_MISSING");
        }

        var stored = new ImportDraft(questions, draft.DetectedLanguage, warnings.Count == 0 ? null : warnings);
        job.Complete(JsonSerializer.Serialize(stored, AiJson.Options), model, now);
        return 0;
    }

    private int Quality(AiJob job, JsonElement result, string? model, DateTimeOffset now)
    {
        var review = AiResultParser.Deserialize<QualityReviewResult>(result);
        if (review is null || review.Issues.Count > MaxIssues || job.TestId is not { } testId
            || Cut(text.Plain(review.Summary), DomainLimits.Description) is not { } summary)
        {
            return -1;
        }

        var map = PseudonymMap.Parse(job.PseudonymMapJson);
        var issues = new List<QualityIssueDto>(review.Issues.Count);
        foreach (var issue in review.Issues)
        {
            Guid? questionId = null;
            if (issue.QuestionRef is { } reference)
            {
                if (!map.TryResolve(reference, PseudonymKind.Question, out var id))
                {
                    return -1;
                }

                questionId = id;
            }

            if (!AiResultParser.IsCode(issue.Code) || !Severities.Contains(issue.Severity)
                || Cut(text.Plain(issue.Message), MaxIssueText) is not { } message)
            {
                return -1;
            }

            issues.Add(new QualityIssueDto(questionId, issue.Code, issue.Severity, message,
                Cut(text.Plain(issue.Suggestion), MaxIssueText)));
        }

        var json = JsonSerializer.Serialize(issues, DomainJson.Options);
        db.QualityReports.Add(QualityReport.Create(testId, json, issues.Count, summary, job.Language, model, job.Id, now));
        job.Complete(json, model, now);
        return 1;
    }

    private async Task<int> EssaysAsync(AiJob job, JsonElement result, string? model, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var assist = AiResultParser.Deserialize<EssayAssistResult>(result);
        if (assist is null || assist.Suggestions.Count > AiEssayAssistRequest.MaxEssays
            || job is not { TestId: { } testId, TargetId: { } questionId })
        {
            return -1;
        }

        var maxPoints = await db.Questions.AsNoTracking().Where(q => q.Id == questionId).Select(q => (decimal?)q.Points)
            .SingleOrDefaultAsync(cancellationToken);
        if (maxPoints is not { } max)
        {
            return -1;
        }

        var map = PseudonymMap.Parse(job.PseudonymMapJson);
        var created = new List<EssaySuggestion>(assist.Suggestions.Count);
        foreach (var suggestion in assist.Suggestions)
        {
            if (!map.TryResolve(suggestion.EssayRef, PseudonymKind.Attempt, out var attemptId)
                || created.Exists(s => s.AttemptId == attemptId)
                || Essay(suggestion, max) is not { } parsed)
            {
                return -1;
            }

            created.Add(EssaySuggestion.Create(testId, attemptId, questionId, parsed.Score, max, parsed.Justification,
                parsed.RubricJson, parsed.FlagsJson, job.Id, now));
        }

        // A new suggestion replaces an older one that nobody accepted yet.
        var attemptIds = created.ConvertAll(s => s.AttemptId);
        var stale = await db.EssaySuggestions
            .Where(s => s.QuestionId == questionId && attemptIds.Contains(s.AttemptId) && s.AcceptedAt == null)
            .ToListAsync(cancellationToken);
        db.EssaySuggestions.RemoveRange(stale);
        db.EssaySuggestions.AddRange(created);
        job.Complete(JsonSerializer.Serialize(created.ConvertAll(s => s.Id), AiJson.Options), model, now);
        return created.Count;
    }

    private ParsedEssay? Essay(EssayAssessment suggestion, decimal max)
    {
        if (Cut(text.Plain(suggestion.Justification), MaxJustification) is not { } justification
            || (suggestion.RubricMatches?.Count ?? 0) > MaxRubricMatches
            || (suggestion.Flags?.Count ?? 0) > MaxFlags || !(suggestion.Flags ?? []).All(AiResultParser.IsCode))
        {
            return null;
        }

        var matches = new List<RubricMatchDto>();
        foreach (var match in suggestion.RubricMatches ?? [])
        {
            if (Cut(text.Plain(match.Criterion), MaxCriterion) is not { } criterion)
            {
                return null;
            }

            matches.Add(new RubricMatchDto(criterion, Points(match.Points, max), Cut(text.Plain(match.EvidenceQuote), MaxQuote)));
        }

        var flags = suggestion.Flags is { Count: > 0 } list ? JsonSerializer.Serialize(list.Distinct(StringComparer.Ordinal), DomainJson.Options) : null;
        return new ParsedEssay(Points(suggestion.Points, max), justification, JsonSerializer.Serialize(matches, DomainJson.Options), flags);
    }

    private static int Calculated(AiJob job, JsonElement result, string? model, DateTimeOffset now)
    {
        var proposal = AiResultParser.Deserialize<CalculatedProposal>(result);
        if (proposal is null || job.TargetId is not { } questionId || string.IsNullOrWhiteSpace(proposal.Text)
            || proposal.Text.Length > DomainLimits.QuestionText || (proposal.Explanation?.Length ?? 0) > DomainLimits.Explanation
            || !(proposal.Warnings ?? []).All(AiResultParser.IsCode) || (proposal.Warnings?.Count ?? 0) > MaxFlags
            || CalculatedKeyOf(proposal) is not { } key)
        {
            return -1;
        }

        var draft = new CalculatedDraft(questionId, proposal.Text, JsonSerializer.SerializeToElement<AnswerKey>(key, DomainJson.Options),
            proposal.Explanation, proposal.Warnings);
        job.Complete(JsonSerializer.Serialize(draft, AiJson.Options), model, now);
        return 0;
    }

    /// <summary>A valid calculated key whose every variable appears in the text as <c>{name}</c>.</summary>
    internal static CalculatedKey? CalculatedKeyOf(CalculatedProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        if (proposal.AnswerKey.ValueKind != JsonValueKind.Object
            || proposal.AnswerKey.GetRawText().Length > AiResultParser.MaxAnswerKeyLength)
        {
            return null;
        }

        try
        {
            return proposal.AnswerKey.Deserialize<AnswerKey>(DomainJson.Options) is CalculatedKey key
                && key.Validate(QuestionType.Calculated) is null
                && key.Variables.All(v => proposal.Text.Contains('{' + v.Name + '}', StringComparison.Ordinal))
                ? key
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (NotSupportedException)
        {
            return null;
        }
    }

    /// <summary>Clamped to [0, max] and rounded to half points.</summary>
    internal static decimal Points(decimal points, decimal max) =>
        Math.Clamp(Math.Round(points * 2, MidpointRounding.AwayFromZero) / 2, 0, max);

    private static string? Cut(string? value, int max)
    {
        if (value is null || value.Length <= max)
        {
            return value;
        }

        return value[..max].TrimEnd();
    }

    private sealed record ParsedEssay(decimal Score, string Justification, string RubricJson, string? FlagsJson);
}
