namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>A graded line: score, percentage and its grades on the module's scale.</summary>
internal sealed record GradeLine(decimal? Score, decimal? MaxScore, decimal? Percent, string? Letter, int? Traditional, RecordStatus Status);
