using ApecShield.Domain.Integrity;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Result of an attempt analysis (spec §12.5).</summary>
internal sealed record AttemptAnalysisResult(
    int RiskScore,
    RiskLevel RiskLevel,
    IReadOnlyList<AnalysisSignal> Signals,
    string Summary,
    string? SummarySource = null);
