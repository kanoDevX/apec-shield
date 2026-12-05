using ApecShield.Domain.Integrity;

namespace ApecShield.Infrastructure.Documents.Pdf;

internal sealed record AiIntegritySummary(RiskLevel Level, int Score, string Summary, IReadOnlyList<string> Signals, DateTimeOffset GeneratedAt);
