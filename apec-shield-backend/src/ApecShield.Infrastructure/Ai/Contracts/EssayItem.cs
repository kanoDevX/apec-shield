namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>One essay: <see cref="EssayRef"/> is the attempt's pseudonymous ref; the text is already scrubbed of PII.</summary>
internal sealed record EssayItem(string EssayRef, string Text);
