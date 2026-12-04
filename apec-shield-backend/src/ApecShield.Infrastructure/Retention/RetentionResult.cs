namespace ApecShield.Infrastructure.Retention;

/// <summary>What one purge run deleted.</summary>
public sealed record RetentionResult(int ViolationEvents, int QuestionVisits, int RefreshTokens)
{
    public int Total => ViolationEvents + QuestionVisits + RefreshTokens;
}
