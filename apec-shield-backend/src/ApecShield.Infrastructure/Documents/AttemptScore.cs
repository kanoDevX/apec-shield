using ApecShield.Infrastructure.Gradebook;

namespace ApecShield.Infrastructure.Documents;

/// <summary>A non-practice attempt with its raw score, for the documents.</summary>
internal sealed record AttemptScore(AttemptGradeFact Fact, decimal? Score, decimal? MaxScore, DateTimeOffset StartedAt);
