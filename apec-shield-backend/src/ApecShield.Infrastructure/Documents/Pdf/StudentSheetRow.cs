namespace ApecShield.Infrastructure.Documents.Pdf;

internal sealed record StudentSheetRow(string Test, DateTimeOffset? Date, decimal? Weight, GradeLine Grade);
