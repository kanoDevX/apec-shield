namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>Values written to SQL Server <c>SESSION_CONTEXT</c> for row-level security.</summary>
public sealed record DbSessionValues(Guid? UserId, string? Role)
{
    public static DbSessionValues Anonymous { get; } = new(null, null);

    public bool IsEmpty => UserId is null && Role is null;
}
