namespace ApecShield.Infrastructure.Ai.Import;

/// <summary>A file whose content was verified to match its extension.</summary>
internal sealed record InspectedAiFile(string ContentType, string Extension);
