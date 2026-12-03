namespace ApecShield.Infrastructure.Persistence.Security;

/// <summary>Supplies the identity that row-level security filters by on each opened connection.</summary>
public interface IDbSessionContextSource
{
    DbSessionValues Current { get; }
}
