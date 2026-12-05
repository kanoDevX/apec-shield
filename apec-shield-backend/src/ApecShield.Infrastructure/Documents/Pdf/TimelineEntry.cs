namespace ApecShield.Infrastructure.Documents.Pdf;

/// <summary>One line of an incident timeline; <see cref="Event"/> and <see cref="Detail"/> are already localised.</summary>
internal sealed record TimelineEntry(DateTimeOffset At, string Event, string? Detail);
