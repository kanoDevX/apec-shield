using ApecShield.Domain.Integrity;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Result of an attempt analysis.</summary>
internal sealed record AttemptAnalysisResult(
    int RiskScore,
    RiskLevel RiskLevel,
    IReadOnlyList<AnalysisSignal> Signals,
    string Summary,
    string? SummarySource = null);
