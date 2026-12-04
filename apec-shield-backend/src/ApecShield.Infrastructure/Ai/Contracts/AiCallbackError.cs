namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Why the AI service could not finish a job. The message is logged only, never shown.</summary>
internal sealed record AiCallbackError(string? Code = null, string? Message = null);
