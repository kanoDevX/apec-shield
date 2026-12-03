namespace ApecShield.Domain.Common;

/// <summary>Entities whose creation and modification timestamps are maintained automatically.</summary>
public interface IAuditable
{
    DateTimeOffset CreatedAt { get; set; }

    DateTimeOffset? UpdatedAt { get; set; }
}
