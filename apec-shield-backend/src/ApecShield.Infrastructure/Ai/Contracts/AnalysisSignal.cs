using System.Text.Json;
using ApecShield.Domain.Integrity;

namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>A computed integrity signal with its evidence (numbers only).</summary>
internal sealed record AnalysisSignal(
    string Code,
    RiskLevel Severity,
    int Weight,
    IReadOnlyList<string>? QuestionRefs = null,
    JsonElement? Evidence = null);
