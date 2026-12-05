namespace ApecShield.Infrastructure.Compliance;

/// <summary>The content of a personal data export (serialised to <c>data.json</c>).</summary>
internal sealed record PersonalData(
    PersonalData.Profile Account,
    IReadOnlyList<string> Groups,
    IReadOnlyList<PersonalData.ModuleRow> Modules,
    IReadOnlyList<PersonalData.AttemptRow> Attempts,
    IReadOnlyList<PersonalData.ViolationRow> Violations,
    IReadOnlyList<PersonalData.AppealRow> Appeals,
    IReadOnlyList<PersonalData.ConsentRow> Consents,
    IReadOnlyList<PersonalData.NotificationRow> Notifications,
    IReadOnlyList<PersonalData.ActivityRow> Activity,
    DateTimeOffset ExportedAt)
{
    internal sealed record Profile(Guid Id, string UserName, string FullName, string? Email, string? Phone, string Language,
        IReadOnlyList<string> Roles, bool IsActive, DateTimeOffset CreatedAt, DateTimeOffset? LastLoginAt);

    internal sealed record ModuleRow(string Code, string Subject);

    internal sealed record AttemptRow(Guid Id, string Test, int Number, string Status, DateTimeOffset StartedAt, DateTimeOffset? FinishedAt,
        decimal? Score, decimal? MaxScore, int Violations);

    internal sealed record ViolationRow(Guid AttemptId, string Type, DateTimeOffset At, string Action);

    internal sealed record AppealRow(Guid AttemptId, string Text, string Status, string? Reply, DateTimeOffset CreatedAt,
        DateTimeOffset? ResolvedAt);

    internal sealed record ConsentRow(int Version, string Language, DateTimeOffset AcceptedAt);

    internal sealed record NotificationRow(string Type, DateTimeOffset CreatedAt, DateTimeOffset? ReadAt);

    internal sealed record ActivityRow(string Action, string Entity, DateTimeOffset At);
}
