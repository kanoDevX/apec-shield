namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary><c>POST /v1/jobs/calculated-variants</c>.</summary>
internal sealed record CalculatedVariantsRequest(Guid JobId, string Language, CalculatedSource SourceQuestion);
