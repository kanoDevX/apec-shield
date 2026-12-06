using System.Text.Json;
using System.Text.RegularExpressions;
using ApecShield.Application.Common;
using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Common;
using ApecShield.Domain.Integrity;
using ApecShield.Infrastructure.Ai.Contracts;

namespace ApecShield.Infrastructure.Ai.Results;

/// <summary>
/// Validates AI results against the typed contracts of spec §12.4–12.6 and hard limits. The AI service is trusted to
/// sign its callbacks, not to be correct: anything out of range, any unknown ref and any unexpected evidence shape makes
/// the whole result invalid (<c>AI_RESULT_INVALID</c>). Each method returns <c>null</c> when the result is invalid.
/// </summary>
internal static partial class AiResultParser
{
    public const int MaxSummaryLength = 2000;
    private const int MaxSignals = 50;
    private const int MaxPairs = 5000;
    private const int MaxWarnings = 50;
    private const int MaxEvidenceProperties = 20;
    private const int MaxEvidenceString = 64;
    internal const int MaxAnswerKeyLength = 20_000;
    private const int MaxSourceQuote = 300;

    private static readonly HashSet<string> AnswerSources = new(["Marked", "AiSuggested", "Missing"], StringComparer.Ordinal);
    private static readonly HashSet<string> SummarySources = new(["llm", "template"], StringComparer.Ordinal);

    /// <summary>The draft re-serialized from the typed contract (unknown members dropped).</summary>
    public static string? ParseImport(JsonElement result) =>
        ParseDraft(result) is { } draft ? JsonSerializer.Serialize(draft, AiJson.Options) : null;

    /// <summary>A validated draft of import, generation or translation (spec §12.4 shape).</summary>
    public static ImportDraft? ParseDraft(JsonElement result)
    {
        var draft = Deserialize<ImportDraft>(result);
        if (draft is null || draft.Questions.Count > DomainLimits.MaxQuestionsPerTest
            || !Codes(draft.Warnings) || (draft.DetectedLanguage is { } language && !LanguageCodes.IsSupported(language))
            || draft.Stats is { } stats && (stats.Pages < 0 || stats.Characters < 0 || stats.QuestionsFound < 0 || stats.Chunks < 0)
            || !draft.Questions.All(IsValid) || draft.Questions.DistinctBy(q => q.ClientRef, StringComparer.Ordinal).Count() != draft.Questions.Count)
        {
            return null;
        }

        return draft;
    }

    /// <summary>Whether <paramref name="code"/> looks like an error or warning code (<c>UPPER_SNAKE</c>).</summary>
    public static bool IsCode(string? code) => code is not null && CodePattern().IsMatch(code);

    public static ParsedFindings? ParseAttempt(JsonElement result, PseudonymMap map, IAiTextSanitizer text)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(text);
        var analysis = Deserialize<AttemptAnalysisResult>(result);
        if (analysis is null || analysis.RiskScore is < 0 or > 100 || analysis.Signals.Count > MaxSignals
            || !Source(analysis.SummarySource) || text.Plain(analysis.Summary) is not { } summary)
        {
            return null;
        }

        var signals = new List<StoredSignal>(analysis.Signals.Count);
        foreach (var signal in analysis.Signals)
        {
            if (!CodePattern().IsMatch(signal.Code) || signal.Weight is < 0 or > 100 || !IsEvidence(signal.Evidence))
            {
                return null;
            }

            var ids = new List<Guid>();
            foreach (var reference in signal.QuestionRefs ?? [])
            {
                if (!map.TryResolve(reference, PseudonymKind.Question, out var id))
                {
                    return null;
                }

                ids.Add(id);
            }

            signals.Add(new StoredSignal(signal.Code, signal.Severity, signal.Weight, ids, signal.Evidence));
        }

        return new ParsedFindings(analysis.RiskScore, JsonSerializer.Serialize(signals, AiJson.Options), summary);
    }

    public static ParsedFindings? ParseCohort(JsonElement result, PseudonymMap map, IAiTextSanitizer text)
    {
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(text);
        var analysis = Deserialize<CohortAnalysisResult>(result);
        if (analysis is null || analysis.Pairs.Count > MaxPairs || !Source(analysis.SummarySource)
            || text.Plain(analysis.Summary) is not { } summary)
        {
            return null;
        }

        var pairs = new List<StoredCohortPair>(analysis.Pairs.Count);
        foreach (var pair in analysis.Pairs)
        {
            if (!map.TryResolve(pair.AttemptRefA, PseudonymKind.Attempt, out var a)
                || !map.TryResolve(pair.AttemptRefB, PseudonymKind.Attempt, out var b) || a == b
                || pair.SharedWrongAnswers < 0 || !IsRate(pair.SharedWrongRate) || !IsRate(pair.AnswerSyncScore)
                || (pair.EssaySimilarity is { } similarity && !IsRate(similarity)) || !IsEvidence(pair.Evidence))
            {
                return null;
            }

            pairs.Add(new StoredCohortPair(a, b, pair.Level, pair.SharedWrongAnswers, pair.SharedWrongRate,
                pair.AnswerSyncScore, pair.EssaySimilarity, pair.Evidence));
        }

        var risk = pairs.Count == 0 ? 0 : pairs.Max(p => LevelScore(p.Level));
        return new ParsedFindings(risk, JsonSerializer.Serialize(pairs, AiJson.Options), summary);
    }

    /// <summary>An error code from the AI service if it looks like one, otherwise the generic <c>AI_JOB_FAILED</c>.</summary>
    public static string ErrorCode(string? code) =>
        code is not null && CodePattern().IsMatch(code) ? code : AiErrors.JobFailed;

    /// <summary>A model name (e.g. <c>meta-llama/llama-3.3-70b-instruct:free</c>) or <c>null</c> if it looks like anything else.</summary>
    public static string? ModelName(string? model) =>
        model is not null && ModelPattern().IsMatch(model) ? model : null;

    internal static int LevelScore(RiskLevel level) => level switch
    {
        RiskLevel.High => 85,
        RiskLevel.Medium => 55,
        _ => 20,
    };

    private static bool IsValid(DraftQuestion question) =>
        ClientRefPattern().IsMatch(question.ClientRef)
        && !string.IsNullOrWhiteSpace(question.Text) && question.Text.Length <= DomainLimits.QuestionText
        && question.Points is > 0 and <= 1000
        && (question.Options ?? []).Count <= DomainLimits.MaxOptions
        && (question.Options ?? []).All(o => o.Text.Length <= DomainLimits.OptionText)
        && (question.Explanation?.Length ?? 0) <= DomainLimits.Explanation
        && AnswerSources.Contains(question.AnswerSource)
        && question.Confidence is >= 0 and <= 1
        && Codes(question.Warnings)
        && question.SourcePage is null or (>= 1 and <= 10_000)
        && (question.SourceQuote?.Length ?? 0) <= MaxSourceQuote
        && (question.BloomLevel is null || BloomPattern().IsMatch(question.BloomLevel))
        && (question.AnswerKey is not { } key || key.ValueKind is JsonValueKind.Object or JsonValueKind.Null
            && key.GetRawText().Length <= MaxAnswerKeyLength);

    private static bool Codes(IReadOnlyList<string>? codes) =>
        codes is null || (codes.Count <= MaxWarnings && codes.All(c => CodePattern().IsMatch(c)));

    private static bool Source(string? source) => source is null || SummarySources.Contains(source);

    private static bool IsRate(double value) => value is >= 0 and <= 1 && double.IsFinite(value);

    /// <summary>Evidence is a flat object of numbers, booleans, nulls and short strings.</summary>
    private static bool IsEvidence(JsonElement? evidence)
    {
        if (evidence is not { } value || value.ValueKind == JsonValueKind.Null)
        {
            return true;
        }

        if (value.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        var count = 0;
        foreach (var property in value.EnumerateObject())
        {
            if (++count > MaxEvidenceProperties || property.Name.Length > MaxEvidenceString)
            {
                return false;
            }

            var ok = property.Value.ValueKind switch
            {
                JsonValueKind.Number or JsonValueKind.True or JsonValueKind.False or JsonValueKind.Null => true,
                JsonValueKind.String => property.Value.GetString()!.Length <= MaxEvidenceString,
                _ => false,
            };
            if (!ok)
            {
                return false;
            }
        }

        return true;
    }

    internal static T? Deserialize<T>(JsonElement element)
        where T : class
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        try
        {
            return element.Deserialize<T>(AiJson.Options);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    [GeneratedRegex("^[A-Z][A-Z0-9_]{1,63}$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex CodePattern();

    [GeneratedRegex("^[A-Za-z0-9._:/@+-]{1,100}$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex ModelPattern();

    [GeneratedRegex("^[A-Za-z0-9_-]{1,32}$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex ClientRefPattern();

    [GeneratedRegex("^[A-Za-z]{1,20}$", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex BloomPattern();
}
