namespace ApecShield.Infrastructure.Retention;

/// <summary>
/// What one purge run did. DocumentContents / DataExports: expired PDFs and export zips dropped (their records stay);
/// AnonymisedAccounts: deactivated accounts past <c>Retention.DeactivatedAccountYears</c>.
/// </summary>
public sealed record RetentionResult(int ViolationEvents, int QuestionVisits, int RefreshTokens, int DocumentContents = 0)
{
    public int Notifications { get; init; }

    public int OutboxMessages { get; init; }

    public int DataExports { get; init; }

    public int AnonymisedAccounts { get; init; }

    public int Total => ViolationEvents + QuestionVisits + RefreshTokens + DocumentContents + Notifications + OutboxMessages
        + DataExports + AnonymisedAccounts;
}
