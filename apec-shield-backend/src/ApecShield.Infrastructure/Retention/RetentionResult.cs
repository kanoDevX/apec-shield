namespace ApecShield.Infrastructure.Retention;

/// <summary>What one purge run deleted (DocumentContents: expired PDFs dropped; their records and hashes stay).</summary>
public sealed record RetentionResult(int ViolationEvents, int QuestionVisits, int RefreshTokens, int DocumentContents = 0)
{
    public int Total => ViolationEvents + QuestionVisits + RefreshTokens + DocumentContents;
}
