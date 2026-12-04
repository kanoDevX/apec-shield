namespace ApecShield.Infrastructure.Ai.Results;

/// <summary>Turns AI-written text into stored plain text.</summary>
internal interface IAiTextSanitizer
{
    /// <summary>Plain text (markup removed, control characters dropped, at most 2000 characters), or <c>null</c> if empty.</summary>
    string? Plain(string? text);
}
