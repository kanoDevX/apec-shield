namespace ApecShield.Infrastructure.Ai.Results;

/// <summary>A validated analysis result ready to become an integrity report (refs already mapped to ids).</summary>
internal sealed record ParsedFindings(int RiskScore, string SignalsJson, string Summary);
