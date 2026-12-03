namespace ApecShield.Infrastructure.Persistence;

/// <summary>Names of the global query filters (use with <c>IgnoreQueryFilters([...])</c>).</summary>
public static class QueryFilters
{
    /// <summary>Hides archived modules and tests.</summary>
    public const string SoftDelete = "SoftDelete";
}
